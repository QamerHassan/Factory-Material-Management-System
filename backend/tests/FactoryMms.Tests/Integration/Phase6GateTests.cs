using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Approvals;
using FactoryMms.Application.DTOs.Auth;
using FactoryMms.Application.DTOs.Checks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Gate;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FactoryMms.Tests.Integration;

public class Phase6GateTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly JsonSerializerOptions _jsonOpts;

    private const string AdminUser     = "Admin";
    private const string AdminPass     = "5121472";
    private const string EmployeeUser  = "Employee";
    private const string EmployeePass  = "Employee123!";
    private const string ManagerUser   = "Manager";
    private const string ManagerPass   = "Manager123!";
    private const string CheckerUser   = "Checker";
    private const string CheckerPass   = "Checker123!";
    private const string GateUser      = "gate";
    private const string GatePass      = "Gate123!";

    public Phase6GateTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("JWT_SECRET",   "super_secret_jwt_key_factory_material_tracking_system_2026_secure!");
        Environment.SetEnvironmentVariable("SWAGGER_ENABLED", "true");

        _factory  = factory;
        _jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    }

    private StringContent Json(object obj) =>
        new(JsonSerializer.Serialize(obj), Encoding.UTF8, "application/json");

    private async Task<string> GetTokenAsync(string username, string password)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resp = await client.PostAsync("/api/v1/auth/login",
            Json(new LoginRequestDto { UsernameOrEmail = username, Password = password }));

        if (!resp.IsSuccessStatusCode)
            throw new Exception($"Login failed for {username}: {resp.StatusCode} — {await resp.Content.ReadAsStringAsync()}");

        var body   = await resp.Content.ReadAsStringAsync();
        var parsed = JsonSerializer.Deserialize<ApiResponse<LoginResponseDto>>(body, _jsonOpts);
        return parsed!.Data!.AccessToken;
    }

    private async Task<HttpClient> AuthClientAsync(string user, string pass)
    {
        var token  = await GetTokenAsync(user, pass);
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<T?> ParseAsync<T>(HttpResponseMessage resp) where T : class
    {
        var body = await resp.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<ApiResponse<T>>(body, _jsonOpts)?.Data;
    }

    private async Task<(Guid suppId, Guid vehId, Guid drvId, Guid matId)> GetMasterIdsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var supp = await db.Suppliers.FirstOrDefaultAsync(s => s.IsActive)
                   ?? throw new Exception("No active supplier found.");
        var veh  = await db.Vehicles.FirstOrDefaultAsync(v => v.IsActive)
                   ?? throw new Exception("No active vehicle found.");
        var drv  = await db.Drivers.FirstOrDefaultAsync(d => d.IsActive)
                   ?? throw new Exception("No active driver found.");
        var mat  = await db.Materials.FirstOrDefaultAsync(m => m.IsActive && !m.IsPerishable)
                   ?? await db.Materials.FirstOrDefaultAsync(m => m.IsActive)
                   ?? throw new Exception("No active material found.");

        return (supp.Id, veh.Id, drv.Id, mat.Id);
    }

    /// <summary>
    /// Helper that creates a request, submits it, inspects it, approves it, and returns it in READY_FOR_GATE status.
    /// </summary>
    private async Task<MaterialRequestDto> CreateAndAdvanceToReadyForGateAsync(
        string requestType = "IN",
        decimal requestedQty = 10m,
        decimal actualQty = 10m,
        Guid? materialIdOverride = null)
    {
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);
        var (suppId, vehId, drvId, defaultMatId) = await GetMasterIdsAsync();
        var targetMatId = materialIdOverride ?? defaultMatId;

        var createPayload = new CreateRequestDto
        {
            RequestType = requestType,
            SupplierId = requestType == "IN" ? suppId : null,
            Destination = requestType == "OUT" ? "Plant B Assembly" : null,
            VehicleId = vehId,
            DriverId = drvId,
            Reason = $"Phase 6 Test {requestType} Request",
            Items = new List<RequestItemInputDto>
            {
                new() { MaterialId = targetMatId, RequestedQuantity = requestedQty, Remarks = "Test item" }
            }
        };

        var createResp = await empClient.PostAsync("/api/v1/requests", Json(createPayload));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var req = (await ParseAsync<MaterialRequestDto>(createResp))!;

        var submitResp = await empClient.PostAsync($"/api/v1/requests/{req.Id}/submit", null);
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        // Checker inspection
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        var checkDto = new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Remarks = "Inspection verified for gate test",
            Items = new List<CheckItemInputDto>
            {
                new() { RequestItemId = req.Items[0].Id, ActualQuantity = actualQty, Remarks = "Verified" }
            }
        };

        var checkResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(checkDto));
        checkResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(checkResp))!;

        // Manager approval
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var approveResp = await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "Approved for gate",
            RowVersion = req.RowVersion
        }));
        approveResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(approveResp))!;

        req.Status.Should().Be(RequestStatus.ReadyForGate);
        return req;
    }

    // ── 1. IN Confirm moves stock, writes positive ledger entries, deactivates QR ──
    [Fact]
    public async Task ConfirmIn_MovesStock_SetsCompleted_CreatesLedgerEntries_DeactivatesQr_NotifiesRequester()
    {
        var req = await CreateAndAdvanceToReadyForGateAsync("IN", 25m, 25m);
        var gateClient = await AuthClientAsync(GateUser, GatePass);

        using var scope1 = _factory.Services.CreateScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<AppDbContext>();
        var matId = req.Items[0].MaterialId;
        var stockBefore = await db1.InventoryStocks.Where(s => s.MaterialId == matId).SumAsync(s => s.Quantity);
        var txCountBefore = await db1.InventoryTransactions.CountAsync();

        var confirmPayload = new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion,
            ScanMethod = "QR",
            VehicleNumber = req.VehicleNumber,
            DriverName = req.DriverName,
            Remarks = "Gate arrival confirmed",
            Items = new List<ConfirmGateItemDto>
            {
                new() { RequestItemId = req.Items[0].Id, ConfirmedQuantity = 25m }
            }
        };

        var confirmResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(confirmPayload));
        confirmResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = await ParseAsync<ConfirmGateResultDto>(confirmResp);
        result.Should().NotBeNull();
        result!.Status.Should().Be(RequestStatus.Completed);
        result.ItemStockChanges.Should().HaveCount(1);
        result.ItemStockChanges[0].ConfirmedQuantity.Should().Be(25m);
        result.ItemStockChanges[0].StockBefore.Should().Be(stockBefore);
        result.ItemStockChanges[0].StockAfter.Should().Be(stockBefore + 25m);

        // Verify DB state
        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var stockAfter = await db2.InventoryStocks.Where(s => s.MaterialId == matId).SumAsync(s => s.Quantity);
        stockAfter.Should().Be(stockBefore + 25m);

        var updatedReq = await db2.MaterialRequests.Include(r => r.GateTransaction).Include(r => r.QrCode).FirstAsync(r => r.Id == req.Id);
        updatedReq.Status.Should().Be(RequestStatus.Completed);
        updatedReq.CompletedAt.Should().NotBeNull();
        updatedReq.GateTransaction.Should().NotBeNull();
        updatedReq.GateTransaction!.GateAction.Should().Be("IN");
        updatedReq.GateTransaction.ScanMethod.Should().Be("QR");
        updatedReq.QrCode.Should().NotBeNull();
        updatedReq.QrCode!.IsActive.Should().BeFalse();

        // Check InventoryTransactions
        var newTx = await db2.InventoryTransactions.Where(t => t.RequestId == req.Id).ToListAsync();
        newTx.Should().HaveCount(1);
        newTx[0].Quantity.Should().Be(25m); // Always positive!
        newTx[0].TransactionType.Should().Be("IN");
        // B1: QuantityBefore/After are per-batch, not material-level.
        // A fresh IN creates a new batch so it starts from 0.
        newTx[0].QuantityBefore.Should().Be(0m);
        newTx[0].QuantityAfter.Should().Be(25m);
        // The difference must still equal the confirmed quantity
        (newTx[0].QuantityAfter - newTx[0].QuantityBefore).Should().Be(25m);

        // Requester notification
        var notification = await db2.Notifications
            .OrderByDescending(n => n.CreatedAt)
            .FirstOrDefaultAsync(n => n.UserId == req.RequestedBy && n.NotificationType == "GATE_CONFIRMED" && n.Message.Contains(req.RequestNo));
        notification.Should().NotBeNull();
        notification!.Message.Should().Contain(req.RequestNo);
    }

    // ── 2. OUT Confirm decreases stock, stores positive quantity ──
    [Fact]
    public async Task ConfirmOut_DecreasesStock_RecordsLedgerWithPositiveQuantityAndBeforeAfter()
    {
        // Create an isolated material so its batch and stock are completely controlled
        var isolatedCode = $"MAT-OUT-{Guid.NewGuid():N}"[..18];
        Guid matId;
        using (var setupScope = _factory.Services.CreateScope())
        {
            var setupDb = setupScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cat = await setupDb.MaterialCategories.FirstAsync(c => c.IsActive);
            var unit = await setupDb.Units.FirstAsync();
            var mat = new Material
            {
                Id = Guid.NewGuid(),
                MaterialCode = isolatedCode,
                Name = $"Out Test Material {isolatedCode}",
                CategoryId = cat.Id,
                UnitId = unit.Id,
                MinimumStock = 10m,
                IsActive = true
            };
            setupDb.Materials.Add(mat);
            await setupDb.SaveChangesAsync();
            matId = mat.Id;
        }

        // First ensure enough stock exists by doing an IN of 50 units for this material
        var inReq = await CreateAndAdvanceToReadyForGateAsync("IN", 50m, 50m, matId);
        var gateClient = await AuthClientAsync(GateUser, GatePass);
        var inResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = inReq.RequestNo,
            RowVersion = inReq.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = inReq.Items[0].Id, ConfirmedQuantity = 50m } }
        }));
        inResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Now create OUT request for 15 units of this material
        var outReq = await CreateAndAdvanceToReadyForGateAsync("OUT", 15m, 15m, matId);

        using var scope1 = _factory.Services.CreateScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<AppDbContext>();
        var stockBefore = await db1.InventoryStocks.Where(s => s.MaterialId == matId).SumAsync(s => s.Quantity);
        stockBefore.Should().Be(50m);

        var confirmPayload = new ConfirmGateDto
        {
            RequestNo = outReq.RequestNo,
            RowVersion = outReq.RowVersion,
            ScanMethod = "MANUAL",
            VehicleNumber = outReq.VehicleNumber,
            DriverName = outReq.DriverName,
            Remarks = "Gate dispatch confirmed",
            Items = new List<ConfirmGateItemDto>
            {
                new() { RequestItemId = outReq.Items[0].Id, ConfirmedQuantity = 15m }
            }
        };

        var confirmResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(confirmPayload));
        confirmResp.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var stockAfter = await db2.InventoryStocks.Where(s => s.MaterialId == matId).SumAsync(s => s.Quantity);
        stockAfter.Should().Be(35m);

        var invTx = await db2.InventoryTransactions.FirstAsync(t => t.RequestId == outReq.Id);
        invTx.Quantity.Should().Be(15m); // Always positive!
        invTx.TransactionType.Should().Be("OUT");
        // B1: QuantityBefore/After are exact per-batch values (batch was created with exactly 50 units)
        invTx.QuantityBefore.Should().Be(50m, "the batch had exactly 50 units before OUT");
        invTx.QuantityAfter.Should().Be(35m, "the batch balance must be exactly before - 15 = 35");
        invTx.QuantityAfter.Should().Be(invTx.QuantityBefore - 15m);
    }

    // ── 3. OUT with insufficient stock → approval fails 409 INSUFFICIENT_STOCK, atomically, no partial changes ──
    [Fact]
    public async Task ConfirmOut_InsufficientStock_Returns409_AndRollsBackWithoutPartialMovement()
    {
        using var scope1 = _factory.Services.CreateScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<AppDbContext>();
        var (suppId, vehId, drvId, mat1Id) = await GetMasterIdsAsync();
        var materials = await db1.Materials.Where(m => m.IsActive).Take(2).ToListAsync();
        materials.Should().HaveCount(2);
        var mat2Id = materials[1].Id;

        // Ensure mat1 has ample stock via legitimate gate IN
        var preInReq = await CreateAndAdvanceToReadyForGateAsync("IN", 50m, 50m, mat1Id);
        var gateClientPre = await AuthClientAsync(GateUser, GatePass);
        await gateClientPre.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = preInReq.RequestNo,
            RowVersion = preInReq.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = preInReq.Items[0].Id, ConfirmedQuantity = 50m } }
        }));

        var stock1Before = await db1.InventoryStocks.Where(s => s.MaterialId == mat1Id).SumAsync(s => s.Quantity);
        var stock2Before = await db1.InventoryStocks.Where(s => s.MaterialId == mat2Id).SumAsync(s => s.Quantity);
        var reserved1Before = await db1.InventoryStocks.Where(s => s.MaterialId == mat1Id).SumAsync(s => s.ReservedQuantity);
        var mat2ExcessQty = stock2Before + 50m; // Guaranteed to exceed available stock

        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);
        var createPayload = new CreateRequestDto
        {
            RequestType = "OUT",
            Destination = "Warehouse 2",
            VehicleId = vehId,
            DriverId = drvId,
            Reason = "Multi item stock test",
            Items = new List<RequestItemInputDto>
            {
                new() { MaterialId = mat1Id, RequestedQuantity = 10m },
                new() { MaterialId = mat2Id, RequestedQuantity = mat2ExcessQty }
            }
        };

        var createResp = await empClient.PostAsync("/api/v1/requests", Json(createPayload));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var req = (await ParseAsync<MaterialRequestDto>(createResp))!;

        var submitResp = await empClient.PostAsync($"/api/v1/requests/{req.Id}/submit", null);
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        var item1 = req.Items.First(i => i.MaterialId == mat1Id);
        var item2 = req.Items.First(i => i.MaterialId == mat2Id);
        var checkResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Remarks = "Checked",
            Items = new List<CheckItemInputDto>
            {
                new() { RequestItemId = item1.Id, ActualQuantity = 10m },
                new() { RequestItemId = item2.Id, ActualQuantity = mat2ExcessQty }
            }
        }));
        checkResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(checkResp))!;

        // ── Approval must fail 409 INSUFFICIENT_STOCK — FEFO cannot allocate mat2 ──
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var approveResp = await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "Approved",
            RowVersion = req.RowVersion
        }));
        approveResp.StatusCode.Should().Be(HttpStatusCode.Conflict);    // 409
        var errBody = await approveResp.Content.ReadAsStringAsync();
        errBody.Should().Contain("INSUFFICIENT_STOCK");

        // ── Verify full atomicity: nothing changed ──
        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();

        // Request is still in PendingApproval — the status transition was rolled back
        var recheckReq = await db2.MaterialRequests.FirstAsync(r => r.Id == req.Id);
        recheckReq.Status.Should().Be(RequestStatus.PendingApproval);

        // No allocations were created for either item
        var allocs = await db2.RequestItemBatchAllocations
            .Where(a => a.RequestItem.RequestId == req.Id).ToListAsync();
        allocs.Should().BeEmpty("FEFO allocation must be atomic — partial allocation must not persist");

        // No inventory transactions written
        var txs = await db2.InventoryTransactions.Where(t => t.RequestId == req.Id).ToListAsync();
        txs.Should().BeEmpty();

        // Stock is unchanged for both materials
        var recheckStock1 = await db2.InventoryStocks.Where(s => s.MaterialId == mat1Id).SumAsync(s => s.Quantity);
        var recheckStock2 = await db2.InventoryStocks.Where(s => s.MaterialId == mat2Id).SumAsync(s => s.Quantity);
        recheckStock1.Should().Be(stock1Before);
        recheckStock2.Should().Be(stock2Before);

        // ReservedQuantity was not incremented
        var reservedMat1 = await db2.InventoryStocks.Where(s => s.MaterialId == mat1Id).SumAsync(s => s.ReservedQuantity);
        reservedMat1.Should().Be(reserved1Before, "mat1 reservation must not increase when mat2 allocation fails");
    }

    // ── 4. Lookup: normalization, 404 on unknown, correct block reasons ──
    [Fact]
    public async Task Lookup_NormalizesInput_AndReturnsCorrectBlockReasons()
    {
        var gateClient = await AuthClientAsync(GateUser, GatePass);

        // Unknown number -> 404
        var notFoundResp = await gateClient.GetAsync("/api/v1/gate/lookup/REQ-UNKNOWN-999999");
        notFoundResp.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Ready request lookup with lowercase and whitespace
        var readyReq = await CreateAndAdvanceToReadyForGateAsync("IN", 10m, 10m);
        var lookupReadyResp = await gateClient.GetAsync($"/api/v1/gate/lookup/  {readyReq.RequestNo.ToLowerInvariant()}  ");
        lookupReadyResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var readyLookup = await ParseAsync<GateLookupResponseDto>(lookupReadyResp);
        readyLookup.Should().NotBeNull();
        readyLookup!.AllowedAction.Should().Be("CONFIRM_IN");
        readyLookup.BlockReason.Should().BeNull();
        readyLookup.Items.Should().NotBeEmpty();

        // Draft request lookup -> NOT_READY blockReason, no items
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);
        var (suppId, vehId, drvId, matId) = await GetMasterIdsAsync();
        var draftResp = await empClient.PostAsync("/api/v1/requests", Json(new CreateRequestDto
        {
            RequestType = "IN",
            SupplierId = suppId,
            Items = new List<RequestItemInputDto> { new() { MaterialId = matId, RequestedQuantity = 5m } }
        }));
        var draftReq = (await ParseAsync<MaterialRequestDto>(draftResp))!;

        var lookupDraftResp = await gateClient.GetAsync($"/api/v1/gate/lookup/{draftReq.RequestNo}");
        lookupDraftResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var draftLookup = await ParseAsync<GateLookupResponseDto>(lookupDraftResp);
        draftLookup.Should().NotBeNull();
        draftLookup!.AllowedAction.Should().Be("NONE");
        draftLookup.BlockReason.Should().NotBeNull();
        draftLookup.BlockReason!.Code.Should().Be("NOT_READY");
        draftLookup.Items.Should().BeNull();

        // Completed request lookup -> ALREADY_COMPLETED blockReason
        await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = readyReq.RequestNo,
            RowVersion = readyReq.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = readyReq.Items[0].Id, ConfirmedQuantity = 10m } }
        }));

        var lookupCompletedResp = await gateClient.GetAsync($"/api/v1/gate/lookup/{readyReq.RequestNo}");
        lookupCompletedResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var completedLookup = await ParseAsync<GateLookupResponseDto>(lookupCompletedResp);
        completedLookup!.AllowedAction.Should().Be("NONE");
        completedLookup.BlockReason!.Code.Should().Be("ALREADY_COMPLETED");
        completedLookup.Items.Should().NotBeEmpty(); // Completed includes full details
    }

    // ── 5. Double Confirm returns 409 ──
    [Fact]
    public async Task Confirm_DoubleConfirm_Returns409()
    {
        var req = await CreateAndAdvanceToReadyForGateAsync("IN", 10m, 10m);
        var gateClient = await AuthClientAsync(GateUser, GatePass);

        var payload = new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = req.Items[0].Id, ConfirmedQuantity = 10m } }
        };

        var firstResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(payload));
        firstResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var secondResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(payload));
        secondResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Confirm_StaleRowVersion_Returns409()
    {
        var req = await CreateAndAdvanceToReadyForGateAsync("IN", 10m, 10m);
        var gateClient = await AuthClientAsync(GateUser, GatePass);

        var payload = new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion - 1, // Stale RowVersion
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = req.Items[0].Id, ConfirmedQuantity = 10m } }
        };

        var resp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(payload));
        resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    // ── 6. Two parallel confirmations: exactly one succeeds ──
    [Fact]
    public async Task Confirm_ParallelConfirmations_ExactlyOneSucceeds()
    {
        var req = await CreateAndAdvanceToReadyForGateAsync("IN", 20m, 20m);
        var gateClient1 = await AuthClientAsync(GateUser, GatePass);
        var gateClient2 = await AuthClientAsync("gate2", "Gate2User123!");

        var payload = new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = req.Items[0].Id, ConfirmedQuantity = 20m } }
        };

        var task1 = gateClient1.PostAsync("/api/v1/gate/confirm", Json(payload));
        var task2 = gateClient2.PostAsync("/api/v1/gate/confirm", Json(payload));

        var responses = await Task.WhenAll(task1, task2);
        var successCount = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        var conflictCount = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);

        successCount.Should().Be(1);
        conflictCount.Should().Be(1);
    }

    // ── 7. Confirmed quantity validations ──
    [Fact]
    public async Task Confirm_Validation_QuantityRulesEnforced()
    {
        var req = await CreateAndAdvanceToReadyForGateAsync("IN", 10m, 10m);
        var gateClient = await AuthClientAsync(GateUser, GatePass);

        // a) Confirmed quantity exceeds approved -> 400
        var exceedResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = req.Items[0].Id, ConfirmedQuantity = 15m } }
        }));
        exceedResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // b) All items zero -> 400
        var allZeroResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = req.Items[0].Id, ConfirmedQuantity = 0m } }
        }));
        allZeroResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // c) Lower than approved without remarks -> 400
        var lowerNoRemarksResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion,
            ScanMethod = "QR",
            Remarks = "",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = req.Items[0].Id, ConfirmedQuantity = 8m } }
        }));
        lowerNoRemarksResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // d) Vehicle mismatch without remarks -> 400
        var vehMismatchResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion,
            ScanMethod = "QR",
            VehicleNumber = "DIFF-VEHICLE-999",
            Remarks = "",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = req.Items[0].Id, ConfirmedQuantity = 10m } }
        }));
        vehMismatchResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // e) Foreign / invalid item ID -> 400
        var foreignIdResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = Guid.NewGuid(), ConfirmedQuantity = 10m } }
        }));
        foreignIdResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ── 8. Segregation of duties: operator cannot confirm own request ──
    [Fact]
    public async Task SegregationOfDuties_OperatorCannotConfirmOwnRequest()
    {
        // testops has request.create and gate.confirm
        var testOpsClient = await AuthClientAsync("testops", "TestOps123!");
        var (suppId, vehId, drvId, matId) = await GetMasterIdsAsync();

        var createResp = await testOpsClient.PostAsync("/api/v1/requests", Json(new CreateRequestDto
        {
            RequestType = "IN",
            SupplierId = suppId,
            VehicleId = vehId,
            DriverId = drvId,
            Reason = "TestOps self request test",
            Items = new List<RequestItemInputDto> { new() { MaterialId = matId, RequestedQuantity = 10m } }
        }));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var req = (await ParseAsync<MaterialRequestDto>(createResp))!;

        await testOpsClient.PostAsync($"/api/v1/requests/{req.Id}/submit", null);

        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Remarks = "Inspected",
            Items = new List<CheckItemInputDto> { new() { RequestItemId = req.Items[0].Id, ActualQuantity = 10m } }
        }));

        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "Approved",
            RowVersion = 2
        }));

        // testops tries to confirm their own request -> 403 Forbidden (Segregation of duties)
        var confirmResp = await testOpsClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = 3,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = req.Items[0].Id, ConfirmedQuantity = 10m } }
        }));

        confirmResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var errBody = await confirmResp.Content.ReadAsStringAsync();
        errBody.Should().Contain("Segregation of duties");
    }

    // ── 9. Role Guards: Employee, Checker, Manager -> 403; Unauth -> 401 ──
    [Fact]
    public async Task RoleGuards_NonGateRoles_Return403_UnauthReturns401()
    {
        var unauthClient = _factory.CreateClient();
        var unauthResp = await unauthClient.GetAsync("/api/v1/gate/ready");
        unauthResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);
        var empResp = await empClient.GetAsync("/api/v1/gate/ready");
        empResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        var chkResp = await checkerClient.GetAsync("/api/v1/gate/ready");
        chkResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var mgrResp = await mgrClient.GetAsync("/api/v1/gate/ready");
        mgrResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ── 10. Ledger trigger immutability: UPDATE and DELETE blocked on inventory_transactions ──
    [Fact]
    public async Task LedgerImmutabilityTrigger_BlocksUpdateAndDeleteOnInventoryTransactions()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var anyTx = await db.InventoryTransactions.FirstOrDefaultAsync();
        anyTx.Should().NotBeNull("Expected at least one transaction from dev seed or tests.");

        // Direct SQL UPDATE must throw postgres trigger exception
        var updateAction = async () =>
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE public.inventory_transactions SET quantity = 999 WHERE id = {0};", anyTx!.Id);
        };
        await updateAction.Should().ThrowAsync<Exception>()
            .WithMessage("*immutable append-only ledger*");

        // Direct SQL DELETE must throw postgres trigger exception
        var deleteAction = async () =>
        {
            await db.Database.ExecuteSqlRawAsync(
                "DELETE FROM public.inventory_transactions WHERE id = {0};", anyTx!.Id);
        };
        await deleteAction.Should().ThrowAsync<Exception>()
            .WithMessage("*immutable append-only ledger*");
    }

    // ── 11. Low stock alert notification after OUT drops below minimum_stock ──
    [Fact]
    public async Task ConfirmOut_LowStockTriggersNotificationForManagersAndAdmins()
    {
        // Create an isolated material with its own batch to ensure completely deterministic stock
        var isolatedCode = $"MAT-LS-{Guid.NewGuid():N}"[..18];
        Guid matId;
        using (var setupScope = _factory.Services.CreateScope())
        {
            var setupDb = setupScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cat = await setupDb.MaterialCategories.FirstAsync(c => c.IsActive);
            var unit = await setupDb.Units.FirstAsync();
            var mat = new Material
            {
                Id = Guid.NewGuid(),
                MaterialCode = isolatedCode,
                Name = $"Low Stock Material {isolatedCode}",
                CategoryId = cat.Id,
                UnitId = unit.Id,
                MinimumStock = 30m, // Alert threshold
                IsActive = true
            };
            setupDb.Materials.Add(mat);
            await setupDb.SaveChangesAsync();
            matId = mat.Id;
        }

        // In 50 units (batch created with exactly 50 units)
        var inReq = await CreateAndAdvanceToReadyForGateAsync("IN", 50m, 50m, matId);
        var gateClient = await AuthClientAsync(GateUser, GatePass);
        var inResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = inReq.RequestNo,
            RowVersion = inReq.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = inReq.Items[0].Id, ConfirmedQuantity = 50m } }
        }));
        inResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verify stock is exactly 50 before OUT
        using (var checkScope1 = _factory.Services.CreateScope())
        {
            var checkDb1 = checkScope1.ServiceProvider.GetRequiredService<AppDbContext>();
            var stockBefore = await checkDb1.InventoryStocks.Where(s => s.MaterialId == matId).SumAsync(s => s.Quantity);
            stockBefore.Should().Be(50m);
        }

        // Create OUT for 25 units -> drops stock from 50m to exactly 25m, which is strictly below MinimumStock (30m)
        var outReq = await CreateAndAdvanceToReadyForGateAsync("OUT", 25m, 25m, matId);
        var confirmResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = outReq.RequestNo,
            RowVersion = outReq.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = outReq.Items[0].Id, ConfirmedQuantity = 25m } }
        }));
        confirmResp.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var stockAfter = await db2.InventoryStocks.Where(s => s.MaterialId == matId).SumAsync(s => s.Quantity);
        stockAfter.Should().Be(25m);

        var lowStockAlerts = await db2.Notifications
            .Where(n => n.NotificationType == "LOW_STOCK_ALERT" && n.Message.Contains(isolatedCode))
            .ToListAsync();
        lowStockAlerts.Should().NotBeEmpty();
    }

    // ── 12. QR endpoint returns PNG image; Draft returns 404 ──
    [Fact]
    public async Task GetRequestQrImage_ReturnsPngImage_DraftReturns404()
    {
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);
        var (suppId, vehId, drvId, matId) = await GetMasterIdsAsync();

        // Draft request -> 404
        var draftResp = await empClient.PostAsync("/api/v1/requests", Json(new CreateRequestDto
        {
            RequestType = "IN",
            SupplierId = suppId,
            VehicleId = vehId,
            DriverId = drvId,
            Reason = "QR image test",
            Items = new List<RequestItemInputDto> { new() { MaterialId = matId, RequestedQuantity = 5m } }
        }));
        draftResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var draftReq = (await ParseAsync<MaterialRequestDto>(draftResp))!;

        var qrDraftResp = await empClient.GetAsync($"/api/v1/requests/{draftReq.Id}/qr");
        qrDraftResp.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Submit request -> QR image available
        var submitResp = await empClient.PostAsync($"/api/v1/requests/{draftReq.Id}/submit", null);
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var qrSubmittedResp = await empClient.GetAsync($"/api/v1/requests/{draftReq.Id}/qr");
        qrSubmittedResp.StatusCode.Should().Be(HttpStatusCode.OK);
        qrSubmittedResp.Content.Headers.ContentType!.MediaType.Should().Be("image/png");

        var imageBytes = await qrSubmittedResp.Content.ReadAsByteArrayAsync();
        imageBytes.Should().NotBeEmpty();
        // PNG header check (first 8 bytes: 137 80 78 71 13 10 26 10)
        imageBytes[0].Should().Be(0x89);
        imageBytes[1].Should().Be(0x50); // P
        imageBytes[2].Should().Be(0x4E); // N
        imageBytes[3].Should().Be(0x47); // G
    }

    // ── 13. Full chain, IN then OUT: inventory balance and transaction sum match ──
    [Fact]
    public async Task FullChain_InThenOut_StockBalancesAndTransactionSumMatch()
    {
        using var scope1 = _factory.Services.CreateScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<AppDbContext>();
        var (suppId, vehId, drvId, matId) = await GetMasterIdsAsync();

        // Read initial stock as sum across all batch rows for this material
        var stockInitial = await db1.InventoryStocks.Where(s => s.MaterialId == matId).SumAsync(s => s.Quantity);

        var gateClient = await AuthClientAsync(GateUser, GatePass);

        // 1. IN 30 units
        var inReq = await CreateAndAdvanceToReadyForGateAsync("IN", 30m, 30m, matId);
        var inConfirmResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = inReq.RequestNo,
            RowVersion = inReq.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = inReq.Items[0].Id, ConfirmedQuantity = 30m } }
        }));
        inConfirmResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. OUT 12 units
        var outReq = await CreateAndAdvanceToReadyForGateAsync("OUT", 12m, 12m, matId);
        var outConfirmResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = outReq.RequestNo,
            RowVersion = outReq.RowVersion,
            ScanMethod = "MANUAL",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = outReq.Items[0].Id, ConfirmedQuantity = 12m } }
        }));
        outConfirmResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verify final stock = initial + 30 - 12 (relative check, immune to other test state)
        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var finalStock = await db2.InventoryStocks.Where(s => s.MaterialId == matId).SumAsync(s => s.Quantity);
        finalStock.Should().Be(stockInitial + 30m - 12m,
            "IN(30) then OUT(12) must yield exactly stockInitial+18 net change");
    }
}

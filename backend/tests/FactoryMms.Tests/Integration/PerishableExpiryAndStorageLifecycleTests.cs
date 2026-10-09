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
using FactoryMms.Application.DTOs.Inventory;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using FactoryMms.Infrastructure.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace FactoryMms.Tests.Integration;

public class PerishableExpiryAndStorageLifecycleTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly JsonSerializerOptions _jsonOpts;

    private const string AdminUser    = "Admin";
    private const string AdminPass    = "5121472";
    private const string EmployeeUser = "employee";
    private const string EmployeePass = "Employee123!";
    private const string ManagerUser  = "manager";
    private const string ManagerPass  = "Manager123!";
    private const string CheckerUser  = "checker";
    private const string CheckerPass  = "Checker123!";
    private const string GateUser     = "gate";
    private const string GatePass     = "Gate123!";

    public PerishableExpiryAndStorageLifecycleTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", "super_secret_jwt_key_factory_material_tracking_system_2026_secure!");
        Environment.SetEnvironmentVariable("SWAGGER_ENABLED", "true");

        _factory = factory;
        _jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    }

    private StringContent Json(object obj) =>
        new(JsonSerializer.Serialize(obj), Encoding.UTF8, "application/json");

    private async Task<string> GetTokenAsync(string username, string password)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resp = await client.PostAsync("/api/v1/auth/login",
            Json(new LoginRequestDto { UsernameOrEmail = username, Password = password }));

        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await resp.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private async Task<HttpClient> AuthClientAsync(string username, string password)
    {
        var token = await GetTokenAsync(username, password);
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<T?> ParseAsync<T>(HttpResponseMessage resp)
    {
        var body = await resp.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("data", out var dataEl))
            return JsonSerializer.Deserialize<T>(dataEl.GetRawText(), _jsonOpts);
        return JsonSerializer.Deserialize<T>(body, _jsonOpts);
    }

    private async Task<(Guid SupplierId, Guid VehicleId, Guid DriverId)> GetMasterRefsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var supp = await db.Suppliers.FirstAsync(s => s.IsActive);
        var veh = await db.Vehicles.FirstAsync(v => v.IsActive);
        var drv = await db.Drivers.FirstAsync(d => d.IsActive);
        return (supp.Id, veh.Id, drv.Id);
    }

    private async Task<Material> CreateIsolatedMaterialAsync(bool isPerishable = true, int? shelfLifeDays = 100, string storageType = "AMBIENT")
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cat = await db.MaterialCategories.FirstAsync(c => c.IsActive);
        var unit = await db.Units.FirstAsync();
        var code = $"MAT-EXP-{Guid.NewGuid():N}"[..18];

        var mat = new Material
        {
            Id = Guid.NewGuid(),
            MaterialCode = code,
            Name = $"Expiry Test Mat {code}",
            CategoryId = cat.Id,
            UnitId = unit.Id,
            MinimumStock = 10m,
            IsActive = true,
            IsPerishable = isPerishable,
            ShelfLifeDays = shelfLifeDays,
            StorageType = storageType
        };

        db.Materials.Add(mat);
        await db.SaveChangesAsync();
        return mat;
    }

    private async Task<MaterialRequestDto> AdvanceInRequestToReadyForGateAsync(Guid materialId, decimal quantity)
    {
        var (suppId, vehId, drvId) = await GetMasterRefsAsync();
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);

        var createPayload = new CreateRequestDto
        {
            RequestType = "IN",
            SupplierId = suppId,
            VehicleId = vehId,
            DriverId = drvId,
            Reason = "Receiving Expiry Test",
            Items = new List<RequestItemInputDto>
            {
                new() { MaterialId = materialId, RequestedQuantity = quantity }
            }
        };

        var createResp = await empClient.PostAsync("/api/v1/requests", Json(createPayload));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var req = (await ParseAsync<MaterialRequestDto>(createResp))!;

        var submitResp = await empClient.PostAsync($"/api/v1/requests/{req.Id}/submit", null);
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        var checkResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Remarks = "Inspection passed",
            Items = new List<CheckItemInputDto>
            {
                new()
                {
                    RequestItemId = req.Items[0].Id,
                    ActualQuantity = quantity,
                    PackagingIntact = true,
                    SmellAppearanceOk = true,
                    LabelLegible = true
                }
            }
        }));
        checkResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(checkResp))!;

        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var approveResp = await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "Approved for receiving",
            RowVersion = req.RowVersion
        }));
        approveResp.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await ParseAsync<MaterialRequestDto>(approveResp))!;
    }

    private async Task<MaterialBatch> ReceiveLegitimateBatchAsync(Guid materialId, decimal quantity, DateTime initialExpiry)
    {
        var readyReq = await AdvanceInRequestToReadyForGateAsync(materialId, quantity);
        var gateClient = await AuthClientAsync(GateUser, GatePass);

        Guid locId;
        using (var locScope = _factory.Services.CreateScope())
        {
            var dbLoc = locScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var loc = await dbLoc.StorageLocations.FirstAsync(l => l.IsActive && l.StorageType == "AMBIENT");
            locId = loc.Id;
        }

        var confirmPayload = new ConfirmGateDto
        {
            RequestNo = readyReq.RequestNo,
            RowVersion = readyReq.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto>
            {
                new()
                {
                    RequestItemId = readyReq.Items[0].Id,
                    ConfirmedQuantity = quantity,
                    BatchNo = $"BATCH-LEGIT-{Guid.NewGuid():N}"[..16],
                    ExpiryDate = initialExpiry,
                    StorageLocationId = locId
                }
            }
        };

        var confirmResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(confirmPayload));
        confirmResp.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.MaterialBatches.FirstAsync(b => b.SourceRequestId == readyReq.Id);
    }

    // ── Item a: Receiving rejects already-expired items ──
    [Fact]
    public async Task Receiving_RejectsAlreadyExpiredItems()
    {
        var mat = await CreateIsolatedMaterialAsync(isPerishable: true, shelfLifeDays: 90);
        var readyReq = await AdvanceInRequestToReadyForGateAsync(mat.Id, 20m);
        var gateClient = await AuthClientAsync(GateUser, GatePass);

        var expiredDate = DateTime.UtcNow.AddDays(-2);
        var confirmPayload = new ConfirmGateDto
        {
            RequestNo = readyReq.RequestNo,
            RowVersion = readyReq.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto>
            {
                new()
                {
                    RequestItemId = readyReq.Items[0].Id,
                    ConfirmedQuantity = 20m,
                    BatchNo = $"BATCH-EXPIRED-{Guid.NewGuid():N}"[..16],
                    ExpiryDate = expiredDate
                }
            }
        };

        var confirmResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(confirmPayload));
        confirmResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var content = await confirmResp.Content.ReadAsStringAsync();
        content.Should().Contain("expired");

        // Verify no batch or inventory was recorded
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var batchCount = await db.MaterialBatches.CountAsync(b => b.SourceRequestId == readyReq.Id);
        batchCount.Should().Be(0);
        var stockSum = await db.InventoryStocks.Where(s => s.MaterialId == mat.Id).SumAsync(s => s.Quantity);
        stockSum.Should().Be(0m);
    }

    // ── Item b: Receiving rejects items below per-material minimum remaining shelf-life % (default 70%) ──
    [Fact]
    public async Task Receiving_RejectsItemsBelowMinimumRemainingShelfLifePercent()
    {
        // 100 days shelf life -> 70% threshold is 70 days remaining
        var mat = await CreateIsolatedMaterialAsync(isPerishable: true, shelfLifeDays: 100);
        var readyReq = await AdvanceInRequestToReadyForGateAsync(mat.Id, 30m);
        var gateClient = await AuthClientAsync(GateUser, GatePass);

        // 1. Attempt receiving with 35 days remaining (~35% < 70%) -> MUST BE REJECTED
        var lowShelfDate = DateTime.UtcNow.AddDays(35);
        var lowShelfPayload = new ConfirmGateDto
        {
            RequestNo = readyReq.RequestNo,
            RowVersion = readyReq.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto>
            {
                new()
                {
                    RequestItemId = readyReq.Items[0].Id,
                    ConfirmedQuantity = 30m,
                    BatchNo = $"BATCH-LOW-{Guid.NewGuid():N}"[..16],
                    ExpiryDate = lowShelfDate
                }
            }
        };

        var lowShelfResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(lowShelfPayload));
        lowShelfResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var lowContent = await lowShelfResp.Content.ReadAsStringAsync();
        lowContent.Should().Contain("70%");

        // 2. Receiving with 85 days remaining (85% >= 70%) -> MUST SUCCEED
        var validShelfDate = DateTime.UtcNow.AddDays(85);
        var validPayload = new ConfirmGateDto
        {
            RequestNo = readyReq.RequestNo,
            RowVersion = readyReq.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto>
            {
                new()
                {
                    RequestItemId = readyReq.Items[0].Id,
                    ConfirmedQuantity = 30m,
                    BatchNo = $"BATCH-VALID-{Guid.NewGuid():N}"[..16],
                    ExpiryDate = validShelfDate
                }
            }
        };

        var validResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(validPayload));
        validResp.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var batch = await db.MaterialBatches.FirstOrDefaultAsync(b => b.SourceRequestId == readyReq.Id);
        batch.Should().NotBeNull();
        batch!.ExpiryDate.Should().BeCloseTo(validShelfDate, TimeSpan.FromSeconds(5));

        var stock = await db.InventoryStocks.Where(s => s.MaterialId == mat.Id).SumAsync(s => s.Quantity);
        stock.Should().Be(30m);
    }

    // ── Item c: Expiry alerts at 7/3/1 days plus the expired-in-stock list ──
    [Fact]
    public async Task ExpiryAlerts_At7_3_1Days_PlusExpiredInStockList()
    {
        var mat = await CreateIsolatedMaterialAsync(isPerishable: true, shelfLifeDays: 90);
        var now = DateTime.UtcNow;

        // Create batches through gate flow to ensure complete ledger and hash continuity
        var b7 = await ReceiveLegitimateBatchAsync(mat.Id, 10m, now.Date.AddDays(75));
        var b3 = await ReceiveLegitimateBatchAsync(mat.Id, 15m, now.Date.AddDays(75));
        var b1 = await ReceiveLegitimateBatchAsync(mat.Id, 20m, now.Date.AddDays(75));
        var bExpired = await ReceiveLegitimateBatchAsync(mat.Id, 25m, now.Date.AddDays(75));

        Guid batch7Id = b7.Id;
        Guid batch3Id = b3.Id;
        Guid batch1Id = b1.Id;
        Guid batchExpiredId = bExpired.Id;

        // Set the exact target expiry dates
        using (var setupScope = _factory.Services.CreateScope())
        {
            var db = setupScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbB7 = await db.MaterialBatches.FirstAsync(b => b.Id == batch7Id);
            var dbB3 = await db.MaterialBatches.FirstAsync(b => b.Id == batch3Id);
            var dbB1 = await db.MaterialBatches.FirstAsync(b => b.Id == batch1Id);
            var dbBExp = await db.MaterialBatches.FirstAsync(b => b.Id == batchExpiredId);

            dbB7.ExpiryDate = now.Date.AddDays(7).AddHours(12);
            dbB3.ExpiryDate = now.Date.AddDays(3).AddHours(12);
            dbB1.ExpiryDate = now.Date.AddDays(1).AddHours(12);
            dbBExp.ExpiryDate = now.AddDays(-2);
            dbBExp.Status = "EXPIRED";

            await db.SaveChangesAsync();
        }

        // Run background expiry processor
        using (var procScope = _factory.Services.CreateScope())
        {
            var svc = ActivatorUtilities.CreateInstance<BatchExpiryBackgroundService>(procScope.ServiceProvider);
            await svc.ProcessBatchExpiryAsync();
        }

        // Verify notifications generated for 7, 3, and 1 days ahead
        using (var verifyScope = _factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();

            var n7 = await db.Notifications.AnyAsync(n => n.NotificationType == "BATCH_EXPIRING_ALERT" && n.Message.Contains($"EXPIRY_ALERT_7D_{batch7Id}"));
            var n3 = await db.Notifications.AnyAsync(n => n.NotificationType == "BATCH_EXPIRING_ALERT" && n.Message.Contains($"EXPIRY_ALERT_3D_{batch3Id}"));
            var n1 = await db.Notifications.AnyAsync(n => n.NotificationType == "BATCH_EXPIRING_ALERT" && n.Message.Contains($"EXPIRY_ALERT_1D_{batch1Id}"));

            n7.Should().BeTrue("7-day expiry notification must be generated");
            n3.Should().BeTrue("3-day expiry notification must be generated");
            n1.Should().BeTrue("1-day expiry notification must be generated");
        }

        // Verify API endpoints: expired in stock and expiring batches
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);

        // 1. GET /api/v1/inventory/batches/expired
        var expiredResp = await mgrClient.GetAsync("/api/v1/inventory/batches/expired");
        expiredResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var expiredBatches = await ParseAsync<List<MaterialBatchDto>>(expiredResp);
        expiredBatches.Should().NotBeNull();
        expiredBatches!.Any(b => b.Id == batchExpiredId).Should().BeTrue("Expired list must contain the expired batch");

        // 2. GET /api/v1/inventory/batches/expiring?days=7
        var expiringResp = await mgrClient.GetAsync("/api/v1/inventory/batches/expiring?days=7");
        expiringResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var expiringBatches = await ParseAsync<List<MaterialBatchDto>>(expiringResp);
        expiringBatches.Should().NotBeNull();
        expiringBatches!.Any(b => b.Id == batch7Id).Should().BeTrue("Expiring list must contain 7D batch");
        expiringBatches.Any(b => b.Id == batch3Id).Should().BeTrue("Expiring list must contain 3D batch");
        expiringBatches.Any(b => b.Id == batch1Id).Should().BeTrue("Expiring list must contain 1D batch");
    }

    // ── Item d: Storage location chosen at receiving and stored ──
    [Fact]
    public async Task StorageLocation_ChosenAtReceivingAndStored()
    {
        var mat = await CreateIsolatedMaterialAsync(isPerishable: false, storageType: "AMBIENT");
        var readyReq = await AdvanceInRequestToReadyForGateAsync(mat.Id, 45m);
        var gateClient = await AuthClientAsync(GateUser, GatePass);

        // Fetch a specific active storage location
        Guid targetLocationId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var loc = await db.StorageLocations.FirstAsync(l => l.IsActive && l.StorageType == "AMBIENT");
            targetLocationId = loc.Id;
        }

        var confirmPayload = new ConfirmGateDto
        {
            RequestNo = readyReq.RequestNo,
            RowVersion = readyReq.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto>
            {
                new()
                {
                    RequestItemId = readyReq.Items[0].Id,
                    ConfirmedQuantity = 45m,
                    StorageLocationId = targetLocationId
                }
            }
        };

        var confirmResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(confirmPayload));
        confirmResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verify stored in DB
        using (var verifyScope = _factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();

            var stock = await db.InventoryStocks
                .Include(s => s.Batch)
                .FirstOrDefaultAsync(s => s.Batch.SourceRequestId == readyReq.Id);

            stock.Should().NotBeNull();
            stock!.LocationId.Should().Be(targetLocationId, "stock row must record the selected storage location");
            stock.Quantity.Should().Be(45m);

            var tx = await db.InventoryTransactions.FirstOrDefaultAsync(t => t.RequestId == readyReq.Id);
            tx.Should().NotBeNull();
            tx!.LocationId.Should().Be(targetLocationId, "ledger transaction must record the chosen storage location");
            tx.Quantity.Should().Be(45m);
        }
    }

    // ── Item e: Batch expiry job idempotency: second run changes nothing, managers notified once ──
    [Fact]
    public async Task BatchExpiryJob_Idempotency_SecondRunChangesNothing_ManagersNotifiedOnce()
    {
        var mat = await CreateIsolatedMaterialAsync(isPerishable: true, shelfLifeDays: 90);
        var now = DateTime.UtcNow;

        // Receive batch through legitimate gate flow to ensure append-only ledger integrity
        var batch = await ReceiveLegitimateBatchAsync(mat.Id, 50m, now.Date.AddDays(80));
        var batchId = batch.Id;

        using (var setupScope = _factory.Services.CreateScope())
        {
            var db = setupScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbBatch = await db.MaterialBatches.FirstAsync(b => b.Id == batchId);
            dbBatch.ExpiryDate = now.AddDays(-1);
            dbBatch.UpdatedAt = now.AddDays(-70);
            await db.SaveChangesAsync();
        }

        // Run 1: Should transition batch to EXPIRED and notify managers
        using (var run1Scope = _factory.Services.CreateScope())
        {
            var svc = ActivatorUtilities.CreateInstance<BatchExpiryBackgroundService>(run1Scope.ServiceProvider);
            await svc.ProcessBatchExpiryAsync();
        }

        int run1NotificationCount;
        int run1AuditCount;
        DateTime run1UpdatedAt;

        using (var check1Scope = _factory.Services.CreateScope())
        {
            var db = check1Scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var b = await db.MaterialBatches.FirstAsync(b => b.Id == batchId);
            b.Status.Should().Be("EXPIRED");
            run1UpdatedAt = b.UpdatedAt;

            var stock = await db.InventoryStocks.Where(s => s.BatchId == batchId).SumAsync(s => s.Quantity);
            stock.Should().Be(50m, "stock quantity must remain preserved in stock table when expired");

            run1NotificationCount = await db.Notifications.CountAsync(n =>
                n.NotificationType == "BATCH_EXPIRED" && n.Message.Contains(b.BatchNo));
            run1NotificationCount.Should().BeGreaterThan(0, "managers must be notified on expiry");

            run1AuditCount = await db.AuditLogs.CountAsync(a =>
                a.Action == "BATCH_EXPIRED" && a.EntityId == batchId);
            run1AuditCount.Should().Be(1, "exactly one audit log created on first transition");
        }

        // Run 2: Idempotent run — must change nothing and send no new notifications
        using (var run2Scope = _factory.Services.CreateScope())
        {
            var svc = ActivatorUtilities.CreateInstance<BatchExpiryBackgroundService>(run2Scope.ServiceProvider);
            await svc.ProcessBatchExpiryAsync();
        }

        using (var check2Scope = _factory.Services.CreateScope())
        {
            var db = check2Scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var b = await db.MaterialBatches.FirstAsync(b => b.Id == batchId);
            b.Status.Should().Be("EXPIRED");
            b.UpdatedAt.Should().Be(run1UpdatedAt, "batch updated_at must remain untouched on second run");

            var stock = await db.InventoryStocks.Where(s => s.BatchId == batchId).SumAsync(s => s.Quantity);
            stock.Should().Be(50m, "stock quantity remains exactly 50m");

            var run2NotificationCount = await db.Notifications.CountAsync(n =>
                n.NotificationType == "BATCH_EXPIRED" && n.Message.Contains(b.BatchNo));
            run2NotificationCount.Should().Be(run1NotificationCount, "no duplicate notifications sent on second run");

            var run2AuditCount = await db.AuditLogs.CountAsync(a =>
                a.Action == "BATCH_EXPIRED" && a.EntityId == batchId);
            run2AuditCount.Should().Be(run1AuditCount, "no duplicate audit logs created on second run");
        }
    }
}

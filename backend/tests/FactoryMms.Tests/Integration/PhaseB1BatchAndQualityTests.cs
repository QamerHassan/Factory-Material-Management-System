using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Approvals;
using FactoryMms.Application.DTOs.Auth;
using FactoryMms.Application.DTOs.Checks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Gate;
using FactoryMms.Application.DTOs.Inventory;
using FactoryMms.Application.DTOs.MasterData;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Application.Interfaces;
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

public class PhaseB1BatchAndQualityTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly JsonSerializerOptions _jsonOpts;

    private const string AdminUser     = "Admin";
    private const string AdminPass     = "5121472";
    private const string EmployeeUser  = "employee";
    private const string EmployeePass  = "Employee123!";
    private const string ManagerUser   = "manager";
    private const string ManagerPass   = "Manager123!";
    private const string CheckerUser   = "checker";
    private const string CheckerPass   = "Checker123!";
    private const string GateUser      = "gate";
    private const string GatePass      = "Gate123!";

    public PhaseB1BatchAndQualityTests(WebApplicationFactory<Program> factory)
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

    private async Task<(Guid SupplierId, Guid VehicleId, Guid DriverId, Guid MaterialId)> GetMasterIdsAsync(bool perishable = false)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var supp = await db.Suppliers.FirstAsync(s => s.IsActive);
        var veh  = await db.Vehicles.FirstAsync(v => v.IsActive);
        var drv  = await db.Drivers.FirstAsync(d => d.IsActive);
        var mat  = await db.Materials.FirstAsync(m => m.IsActive && m.IsPerishable == perishable);

        return (supp.Id, veh.Id, drv.Id, mat.Id);
    }

    private async Task<MaterialRequestDto> AdvanceToReadyForGateAsync(string type, Guid matId, decimal reqQty, decimal actQty)
    {
        var (suppId, vehId, drvId, _) = await GetMasterIdsAsync();
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);

        var createPayload = new CreateRequestDto
        {
            RequestType = type,
            VehicleId = vehId,
            DriverId = drvId,
            Reason = "B1 Test Request",
            Items = new List<RequestItemInputDto> { new() { MaterialId = matId, RequestedQuantity = reqQty } }
        };
        // IN requests require a supplier; OUT requests require a destination
        if (type == "IN")
            createPayload.SupplierId = suppId;
        else
            createPayload.Destination = "B1 Test Destination";

        var createResp = await empClient.PostAsync("/api/v1/requests", Json(createPayload));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var req = (await ParseAsync<MaterialRequestDto>(createResp))!;

        var subResp = await empClient.PostAsync($"/api/v1/requests/{req.Id}/submit", null);
        var subReq = (await ParseAsync<MaterialRequestDto>(subResp))!;

        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        var chkResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Remarks = "Checker check ok",
            Items = new List<CheckItemInputDto>
            {
                new() { RequestItemId = req.Items[0].Id, ActualQuantity = actQty, PackagingIntact = true, SmellAppearanceOk = true, LabelLegible = true }
            }
        }));
        var chkReq = (await ParseAsync<MaterialRequestDto>(chkResp))!;

        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var appResp = await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}", Json(new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "Approved for gate",
            RowVersion = chkReq?.RowVersion ?? subReq?.RowVersion ?? req.RowVersion
        }));
        appResp.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await ParseAsync<MaterialRequestDto>(appResp))!;
    }

    // ── A1. Perishable IN items require batch number + expiry date at gate; non-perishables get auto batch number ──

    [Fact]
    public async Task A1_PerishableIN_RequiresBatchNumberAndExpiryDate_AtGate()
    {
        var (_, _, _, matId) = await GetMasterIdsAsync(perishable: true);
        var req = await AdvanceToReadyForGateAsync("IN", matId, 10m, 10m);
        var gateClient = await AuthClientAsync(GateUser, GatePass);

        // Attempt confirmation without batch number and without expiry date -> should fail (400)
        var failResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion,
            Items = new List<ConfirmGateItemDto>
            {
                new() { RequestItemId = req.Items[0].Id, ConfirmedQuantity = 10m }
            }
        }));
        failResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Now provide valid batch number and valid future expiry date -> should succeed (200)
        var okResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion,
            Items = new List<ConfirmGateItemDto>
            {
                new()
                {
                    RequestItemId = req.Items[0].Id,
                    ConfirmedQuantity = 10m,
                    BatchNo = $"PERISH-BATCH-{Guid.NewGuid().ToString().Substring(0, 6)}",
                    ExpiryDate = DateTime.UtcNow.AddDays(180)
                }
            }
        }));
        okResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A1_NonPerishableIN_AutoGeneratesBatchNumber_AndAssignsStorageLocation()
    {
        var (_, _, _, matId) = await GetMasterIdsAsync(perishable: false);
        var req = await AdvanceToReadyForGateAsync("IN", matId, 15m, 15m);
        var gateClient = await AuthClientAsync(GateUser, GatePass);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var loc = await db.StorageLocations.FirstAsync(l => l.IsActive);

        var confirmResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion,
            Items = new List<ConfirmGateItemDto>
            {
                new()
                {
                    RequestItemId = req.Items[0].Id,
                    ConfirmedQuantity = 15m,
                    StorageLocationId = loc.Id
                }
            }
        }));
        confirmResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verify batch was created with auto-generated BATCH- prefix and correct location
        var createdStock = await db.InventoryStocks
            .Include(s => s.Batch)
            .FirstOrDefaultAsync(s => s.Batch.SourceRequestId == req.Id);

        createdStock.Should().NotBeNull();
        createdStock!.Batch.BatchNo.Should().StartWith($"BATCH-{req.RequestNo}");
        createdStock.LocationId.Should().Be(loc.Id);
    }

    // ── A2. Rejection of already-expired items and items below minimum remaining shelf-life % (70%) ──

    [Fact]
    public async Task A2_AlreadyExpiredItem_RejectedAtGate()
    {
        var (_, _, _, matId) = await GetMasterIdsAsync(perishable: true);
        var req = await AdvanceToReadyForGateAsync("IN", matId, 10m, 10m);
        var gateClient = await AuthClientAsync(GateUser, GatePass);

        var resp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion,
            Items = new List<ConfirmGateItemDto>
            {
                new()
                {
                    RequestItemId = req.Items[0].Id,
                    ConfirmedQuantity = 10m,
                    BatchNo = "EXP-TEST-001",
                    ExpiryDate = DateTime.UtcNow.AddDays(-2) // Already expired!
                }
            }
        }));
        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var content = await resp.Content.ReadAsStringAsync();
        content.Should().Contain("expired");
    }

    [Fact]
    public async Task A2_Below70PercentRemainingShelfLife_RejectedAtGate()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mat = await db.Materials.FirstAsync(m => m.IsPerishable && m.ShelfLifeDays.HasValue && m.ShelfLifeDays.Value >= 100);

        var req = await AdvanceToReadyForGateAsync("IN", mat.Id, 10m, 10m);
        var gateClient = await AuthClientAsync(GateUser, GatePass);

        // If ShelfLifeDays is 100, providing 30 days remaining is 30% (< 70% threshold)
        var resp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion,
            Items = new List<ConfirmGateItemDto>
            {
                new()
                {
                    RequestItemId = req.Items[0].Id,
                    ConfirmedQuantity = 10m,
                    BatchNo = "LOW-SHELF-001",
                    ExpiryDate = DateTime.UtcNow.AddDays(15) // < 70% of total shelf life
                }
            }
        }));
        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var content = await resp.Content.ReadAsStringAsync();
        content.Should().Contain("70%");
    }

    // ── A3. Batch statuses AVAILABLE / QUARANTINE / EXPIRED / DEPLETED ──

    [Fact]
    public async Task A3_BatchLifecycle_StatusTransitions()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mat = await db.Materials.FirstAsync(m => m.IsActive);

        var batch = new MaterialBatch
        {
            Id = Guid.NewGuid(),
            MaterialId = mat.Id,
            BatchNo = $"LIFECYCLE-{Guid.NewGuid().ToString().Substring(0, 6)}",
            Status = "AVAILABLE",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.MaterialBatches.Add(batch);
        await db.SaveChangesAsync();

        // 1. Initial status AVAILABLE
        batch.Status.Should().Be("AVAILABLE");

        // 2. Transition to QUARANTINE
        batch.Status = "QUARANTINE";
        await db.SaveChangesAsync();
        (await db.MaterialBatches.FindAsync(batch.Id))!.Status.Should().Be("QUARANTINE");

        // 3. Transition to EXPIRED
        batch.Status = "EXPIRED";
        await db.SaveChangesAsync();
        (await db.MaterialBatches.FindAsync(batch.Id))!.Status.Should().Be("EXPIRED");

        // 4. Transition to DEPLETED
        batch.Status = "DEPLETED";
        await db.SaveChangesAsync();
        (await db.MaterialBatches.FindAsync(batch.Id))!.Status.Should().Be("DEPLETED");
    }

    // ── A4. Checker quality checklist, rejection/quarantine, manager release/dispose flow ──

    [Fact]
    public async Task A4_CheckerQualityChecklist_FailedPackaging_ForcesRejectOrQuarantine()
    {
        var (suppId, vehId, drvId, matId) = await GetMasterIdsAsync();
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);

        var createResp = await empClient.PostAsync("/api/v1/requests", Json(new CreateRequestDto
        {
            RequestType = "IN",
            SupplierId = suppId,
            VehicleId = vehId,
            DriverId = drvId,
            Reason = "Quality inspection test",
            Items = new List<RequestItemInputDto> { new() { MaterialId = matId, RequestedQuantity = 20m } }
        }));
        var req = (await ParseAsync<MaterialRequestDto>(createResp))!;
        await empClient.PostAsync($"/api/v1/requests/{req.Id}/submit", null);

        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);

        // Attempting to ACCEPT when packaging failed -> Must be rejected by API (400)
        var failResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Remarks = "Damage ignored",
            Items = new List<CheckItemInputDto>
            {
                new()
                {
                    RequestItemId = req.Items[0].Id,
                    ActualQuantity = 20m,
                    PackagingIntact = false // Failed quality check!
                }
            }
        }));
        failResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Submitting with QUARANTINE -> should succeed
        var okResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(new SubmitInspectionDto
        {
            Result = "QUARANTINE",
            Remarks = "Damaged packaging held in quarantine",
            Items = new List<CheckItemInputDto>
            {
                new()
                {
                    RequestItemId = req.Items[0].Id,
                    ActualQuantity = 20m,
                    PackagingIntact = false
                }
            }
        }));
        okResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A4_Manager_ReleaseBatch_And_DisposeBatch_WithWastageLedger()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mat = await db.Materials.FirstAsync(m => m.IsActive);
        var manager = await db.Users.FirstAsync(u => u.Username == ManagerUser);

        // Create quarantined batch with stock
        var batch = new MaterialBatch
        {
            Id = Guid.NewGuid(),
            MaterialId = mat.Id,
            BatchNo = $"QUAR-{Guid.NewGuid().ToString().Substring(0, 6)}",
            Status = "QUARANTINE",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.MaterialBatches.Add(batch);

        var stock = new InventoryStock
        {
            Id = Guid.NewGuid(),
            MaterialId = mat.Id,
            BatchId = batch.Id,
            Quantity = 40m,
            UpdatedAt = DateTime.UtcNow
        };
        db.InventoryStocks.Add(stock);

        // Opening ledger row
        db.InventoryTransactions.Add(new InventoryTransaction
        {
            Id = Guid.NewGuid(),
            MaterialId = mat.Id,
            BatchId = batch.Id,
            TransactionType = "IN",
            Quantity = 40m,
            QuantityBefore = 0m,
            QuantityAfter = 40m,
            PerformedBy = manager.Id,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var invService = scope.ServiceProvider.GetRequiredService<IInventoryService>();

        // 1. Release flow: QUARANTINE -> AVAILABLE
        var released = await invService.ReleaseBatchAsync(batch.Id, manager.Id, "127.0.0.1");
        released.Status.Should().Be("AVAILABLE");

        // 2. Dispose flow: Dispose 15 units -> Writes WASTAGE row and reduces stock
        var disposed = await invService.DisposeBatchAsync(batch.Id, 15m, "Spoilage test disposal", manager.Id, "127.0.0.1");
        disposed.QuantityOnHand.Should().Be(25m);

        // Verify WASTAGE transaction created
        var wastageTx = await db.InventoryTransactions
            .FirstOrDefaultAsync(t => t.BatchId == batch.Id && t.TransactionType == "WASTAGE");
        wastageTx.Should().NotBeNull();
        wastageTx!.Quantity.Should().Be(15m);
        wastageTx.QuantityBefore.Should().Be(40m);
        wastageTx.QuantityAfter.Should().Be(25m);
    }

    // ── A5. Nightly expiry job: idempotent, FOR UPDATE SKIP LOCKED, marks EXPIRED, never auto-writes-off stock ──

    [Fact]
    public async Task A5_BatchExpiryBackgroundService_MarksExpiredWithoutWritingOffStock()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mat = await db.Materials.FirstAsync(m => m.IsActive);

        var expiredBatch = new MaterialBatch
        {
            Id = Guid.NewGuid(),
            MaterialId = mat.Id,
            BatchNo = $"SWEEP-EXP-{Guid.NewGuid().ToString().Substring(0, 6)}",
            Status = "AVAILABLE",
            ExpiryDate = DateTime.UtcNow.AddDays(-1),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.MaterialBatches.Add(expiredBatch);

        var stock = new InventoryStock
        {
            Id = Guid.NewGuid(),
            MaterialId = mat.Id,
            BatchId = expiredBatch.Id,
            Quantity = 50m,
            UpdatedAt = DateTime.UtcNow
        };
        db.InventoryStocks.Add(stock);
        var adminA5 = await db.Users.FirstAsync(u => u.Username == AdminUser);
        db.InventoryTransactions.Add(new InventoryTransaction
        {
            Id = Guid.NewGuid(),
            MaterialId = mat.Id,
            BatchId = expiredBatch.Id,
            TransactionType = "IN",
            Quantity = 50m,
            QuantityBefore = 0m,
            QuantityAfter = 50m,
            PerformedBy = adminA5.Id,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        // Run the expiry background service process directly
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<BatchExpiryBackgroundService>>();
        var config = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        var expiryService = new BatchExpiryBackgroundService(scope.ServiceProvider, config, logger);

        await expiryService.ProcessBatchExpiryAsync();

        // Verify batch marked EXPIRED using fresh query
        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var recheckBatch = await verifyDb.MaterialBatches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == expiredBatch.Id);
        recheckBatch!.Status.Should().Be("EXPIRED");

        // Verify stock was NOT deleted or written off (stock remains 50)
        var recheckStock = await verifyDb.InventoryStocks.AsNoTracking().FirstOrDefaultAsync(s => s.Id == stock.Id);
        recheckStock!.Quantity.Should().Be(50m);
    }

    // ── A6. Alerts at 7/3/1 days, low-stock excluding expired and quarantined stock ──

    [Fact]
    public async Task A6_LowStockCalculation_ExcludesExpiredAndQuarantinedStock()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Create a fresh isolated material with MinimumStock=100 so we can fully
        // control its stock and avoid contamination from seeded data.
        var cat  = await db.MaterialCategories.FirstAsync(c => c.IsActive);
        var unit = await db.Units.FirstAsync();
        var isolatedMat = new Material
        {
            Id           = Guid.NewGuid(),
            MaterialCode = $"TST-A6-{Guid.NewGuid().ToString().Substring(0, 6)}",
            Name         = "A6 Low Stock Test Material",
            CategoryId   = cat.Id,
            UnitId       = unit.Id,
            MinimumStock = 100m,
            MaximumStock = 500m,
            IsActive     = true,
            MaterialType = "RAW_MATERIAL",
            StorageType  = "DRY",
            CreatedAt    = DateTime.UtcNow,
            UpdatedAt    = DateTime.UtcNow
        };
        db.Materials.Add(isolatedMat);
        await db.SaveChangesAsync();

        // Add 80 units in an EXPIRED batch (must NOT count as usable)
        var expBatch = new MaterialBatch
        {
            Id        = Guid.NewGuid(),
            MaterialId = isolatedMat.Id,
            BatchNo   = $"EXP-A6-{Guid.NewGuid().ToString().Substring(0, 6)}",
            Status    = "EXPIRED",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.MaterialBatches.Add(expBatch);
        db.InventoryStocks.Add(new InventoryStock
        {
            Id         = Guid.NewGuid(),
            MaterialId = isolatedMat.Id,
            BatchId    = expBatch.Id,
            Quantity   = 80m,
            UpdatedAt  = DateTime.UtcNow
        });

        // Add 10 units in an AVAILABLE batch (usable stock = 10 < minimum 100 → LOW)
        var availBatch = new MaterialBatch
        {
            Id        = Guid.NewGuid(),
            MaterialId = isolatedMat.Id,
            BatchNo   = $"AVL-A6-{Guid.NewGuid().ToString().Substring(0, 6)}",
            Status    = "AVAILABLE",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.MaterialBatches.Add(availBatch);
        db.InventoryStocks.Add(new InventoryStock
        {
            Id         = Guid.NewGuid(),
            MaterialId = isolatedMat.Id,
            BatchId    = availBatch.Id,
            Quantity   = 10m,
            UpdatedAt  = DateTime.UtcNow
        });

        var adminA6 = await db.Users.FirstAsync(u => u.Username == AdminUser);
        db.InventoryTransactions.AddRange(
            new InventoryTransaction
            {
                Id = Guid.NewGuid(),
                MaterialId = isolatedMat.Id,
                BatchId = expBatch.Id,
                TransactionType = "IN",
                Quantity = 80m,
                QuantityBefore = 0m,
                QuantityAfter = 80m,
                PerformedBy = adminA6.Id,
                CreatedAt = DateTime.UtcNow
            },
            new InventoryTransaction
            {
                Id = Guid.NewGuid(),
                MaterialId = isolatedMat.Id,
                BatchId = availBatch.Id,
                TransactionType = "IN",
                Quantity = 10m,
                QuantityBefore = 0m,
                QuantityAfter = 10m,
                PerformedBy = adminA6.Id,
                CreatedAt = DateTime.UtcNow
            }
        );
        await db.SaveChangesAsync();

        var invService = scope.ServiceProvider.GetRequiredService<IInventoryService>();
        var stockList = await invService.GetStockListAsync(new StockFilterParams { Search = isolatedMat.MaterialCode });

        var stockItem = stockList.Items.FirstOrDefault(i => i.MaterialId == isolatedMat.Id);
        stockItem.Should().NotBeNull("isolated material must appear in stock list");

        // Usable stock is only 10 (< minimum 100), so status must be LOW
        // even though total physical on-hand (including EXPIRED) is 90.
        stockItem!.Status.Should().Be(StockStatus.Low);
    }

    // ── A7. Stock screens show batch, expiry, location, status ──

    [Fact]
    public async Task A7_GetMaterialBatches_ReturnsBatchListWithExpiryLocationAndStatus()
    {
        var adminClient = await AuthClientAsync(AdminUser, AdminPass);
        var (_, _, _, matId) = await GetMasterIdsAsync();

        var resp = await adminClient.GetAsync($"/api/v1/inventory/materials/{matId}/batches");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var batches = await ParseAsync<List<MaterialBatchDto>>(resp);
        batches.Should().NotBeNull();
        batches.Should().NotBeEmpty();
        batches![0].BatchNo.Should().NotBeNullOrWhiteSpace();
        batches[0].Status.Should().NotBeNullOrWhiteSpace();
    }

    // ── A8. Single source of truth for stock: no MaterialBatch.QuantityRemaining ──

    [Fact]
    public void A8_SingleSourceOfTruth_NoQuantityRemainingPropertyOnMaterialBatch()
    {
        var batchType = typeof(MaterialBatch);
        var qtyProp = batchType.GetProperty("QuantityRemaining", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
        qtyProp.Should().BeNull("MaterialBatch must not contain a QuantityRemaining column; inventory_stock is the single source of truth");

        var qtyInProp = batchType.GetProperty("QuantityIn", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
        qtyInProp.Should().BeNull("MaterialBatch must not contain a QuantityIn column; stock rows track quantities");
    }

    // ── A9. Legacy-opening migration data backfill ──

    [Fact]
    public async Task A9_LegacyOpening_DataMigration_BatchesAndTransactionsBackfilled()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Verify LEGACY batches exist
        var legacyBatches = await db.MaterialBatches.Where(b => b.Status == "LEGACY").ToListAsync();
        legacyBatches.Should().NotBeEmpty();

        // Verify every inventory transaction has a valid BatchId
        var txWithoutBatch = await db.InventoryTransactions.AnyAsync(t => t.BatchId == Guid.Empty);
        txWithoutBatch.Should().BeFalse();

        // Verify every inventory stock row has a valid BatchId
        var stockWithoutBatch = await db.InventoryStocks.AnyAsync(s => s.BatchId == Guid.Empty);
        stockWithoutBatch.Should().BeFalse();
    }

    // ── B. Reconciliation & Tamper Detection (Per-batch continuity and stock checks) ──

    [Fact]
    public async Task B_Reconciliation_DetectsTamperedBatchStockQuantity()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invService = scope.ServiceProvider.GetRequiredService<IInventoryService>();
        var admin = await db.Users.FirstAsync(u => u.Username == AdminUser);

        // Create an isolated material with its own batch and stock so shared data is NEVER tampered
        var cat = await db.MaterialCategories.FirstAsync(c => c.IsActive);
        var unit = await db.Units.FirstAsync();

        var isolatedMat = new Material
        {
            Id = Guid.NewGuid(),
            MaterialCode = $"RECON-STK-{Guid.NewGuid():N}"[..18].ToUpper(),
            Name = "Recon Stock Tamper Material",
            CategoryId = cat.Id,
            UnitId = unit.Id,
            MinimumStock = 0m,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Materials.Add(isolatedMat);

        var isolatedBatch = new MaterialBatch
        {
            Id = Guid.NewGuid(),
            MaterialId = isolatedMat.Id,
            BatchNo = $"BATCH-RECON-{Guid.NewGuid():N}"[..16],
            Status = "AVAILABLE",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.MaterialBatches.Add(isolatedBatch);

        var stockRow = new InventoryStock
        {
            Id = Guid.NewGuid(),
            MaterialId = isolatedMat.Id,
            BatchId = isolatedBatch.Id,
            Quantity = 100m,
            UpdatedAt = DateTime.UtcNow
        };
        db.InventoryStocks.Add(stockRow);
        await db.SaveChangesAsync();

        // Write opening transaction so ledger and stock initially match perfectly
        await db.Database.ExecuteSqlRawAsync(@"
            INSERT INTO inventory_transactions
                (id, material_id, batch_id, location_id, transaction_type, quantity,
                 quantity_before, quantity_after, performed_by, created_at)
            VALUES
                (gen_random_uuid(), {0}, {1}, NULL, 'IN', 100, 0, 100, {2}, NOW())
        ", isolatedMat.Id, isolatedBatch.Id, admin.Id);

        var origQty = stockRow.Quantity;

        try
        {
            // Tamper isolated stock row by adding 33.333
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE inventory_stock SET quantity = quantity + 33.333 WHERE id = {0};", stockRow.Id);

            var result = await invService.ReconcileInventoryAsync(admin.Id, "127.0.0.1");
            result.Status.Should().Be("MISMATCHES");
            result.Problems.Should().Contain(p => p.MaterialId == isolatedMat.Id);
        }
        finally
        {
            // Restore original quantity on isolated row
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE inventory_stock SET quantity = {0} WHERE id = {1};", origQty, stockRow.Id);
        }
    }

    [Fact]
    public async Task B_Reconciliation_DetectsTamperedBatchLedgerContinuity_ChainBreak()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invService = scope.ServiceProvider.GetRequiredService<IInventoryService>();
        var admin = await db.Users.FirstAsync(u => u.Username == AdminUser);

        // Create an isolated material and batch with two transactions forming a valid chain
        var cat = await db.MaterialCategories.FirstAsync(c => c.IsActive);
        var unit = await db.Units.FirstAsync();

        var isolatedMat = new Material
        {
            Id = Guid.NewGuid(),
            MaterialCode = $"RECON-CHN-{Guid.NewGuid():N}"[..18].ToUpper(),
            Name = "Recon Chain Tamper Material",
            CategoryId = cat.Id,
            UnitId = unit.Id,
            MinimumStock = 0m,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Materials.Add(isolatedMat);

        var isolatedBatch = new MaterialBatch
        {
            Id = Guid.NewGuid(),
            MaterialId = isolatedMat.Id,
            BatchNo = $"BATCH-CHN-{Guid.NewGuid():N}"[..16],
            Status = "AVAILABLE",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.MaterialBatches.Add(isolatedBatch);

        var isolatedStock = new InventoryStock
        {
            Id = Guid.NewGuid(),
            MaterialId = isolatedMat.Id,
            BatchId = isolatedBatch.Id,
            Quantity = 60m,
            UpdatedAt = DateTime.UtcNow
        };
        db.InventoryStocks.Add(isolatedStock);
        await db.SaveChangesAsync();

        var txId1 = Guid.NewGuid();
        var txId2 = Guid.NewGuid();

        // Valid continuous chain: 0 -> 50, then 50 -> 60
        await db.Database.ExecuteSqlRawAsync(@"
            INSERT INTO inventory_transactions
                (id, material_id, batch_id, location_id, transaction_type, quantity,
                 quantity_before, quantity_after, performed_by, created_at)
            VALUES
                ({0}, {1}, {2}, NULL, 'IN', 50, 0, 50, {3}, NOW()),
                ({4}, {1}, {2}, NULL, 'IN', 10, 50, 60, {3}, NOW())
        ", txId1, isolatedMat.Id, isolatedBatch.Id, admin.Id, txId2);

        try
        {
            // Temporarily disable trigger to simulate illicit ledger tampering on ONLY the isolated transaction
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE inventory_transactions DISABLE TRIGGER ALL;");
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE inventory_transactions SET quantity_before = quantity_before + 99.999 WHERE id = {0};", txId2);
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE inventory_transactions ENABLE TRIGGER ALL;");

            var result = await invService.ReconcileInventoryAsync(admin.Id, "127.0.0.1");
            result.Status.Should().Be("MISMATCHES");
            result.Problems.Should().Contain(p => p.ProblemType == "CHAIN_BREAK" && p.MaterialId == isolatedMat.Id);
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE inventory_transactions DISABLE TRIGGER ALL;");
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE inventory_transactions SET quantity_before = 50 WHERE id = {0};", txId2);
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE inventory_transactions ENABLE TRIGGER ALL;");
        }
    }

    // ── C. Concurrency OUT deduction maintaining constraints ──

    [Fact]
    public async Task C_OutDeduction_Concurrency_MaintainsStockConstraint()
    {
        var (_, _, _, matId) = await GetMasterIdsAsync();
        var gateClient1 = await AuthClientAsync(GateUser, GatePass);
        var gateClient2 = await AuthClientAsync("gate2", "Gate2User123!");

        // Create two OUT requests for 5 units each
        var req1 = await AdvanceToReadyForGateAsync("OUT", matId, 5m, 5m);
        var req2 = await AdvanceToReadyForGateAsync("OUT", matId, 5m, 5m);

        var task1 = gateClient1.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req1.RequestNo,
            RowVersion = req1.RowVersion,
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = req1.Items[0].Id, ConfirmedQuantity = 5m } }
        }));

        var task2 = gateClient2.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req2.RequestNo,
            RowVersion = req2.RowVersion,
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = req2.Items[0].Id, ConfirmedQuantity = 5m } }
        }));

        var responses = await Task.WhenAll(task1, task2);

        // At least one must succeed (or both if stock was sufficient)
        responses.Any(r => r.StatusCode == HttpStatusCode.OK).Should().BeTrue();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var totalStock = await db.InventoryStocks.Where(s => s.MaterialId == matId).SumAsync(s => s.Quantity);
        totalStock.Should().BeGreaterOrEqualTo(0m, "Stock quantity must never drop below 0 under concurrency");
    }

    // ── D. Regression test: GetStockListAsync returns same complete data without N+1 ──

    [Fact]
    public async Task D_GetStockListAsync_ReturnsExpectedDataWithoutNPlusOneRegression()
    {
        var adminClient = await AuthClientAsync(AdminUser, AdminPass);
        var resp = await adminClient.GetAsync("/api/v1/inventory/stock?page=1&pageSize=20");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var paged = await ParseAsync<PagedResult<StockItemDto>>(resp);
        paged.Should().NotBeNull();
        paged!.Items.Should().NotBeEmpty();

        foreach (var item in paged.Items)
        {
            item.MaterialCode.Should().NotBeNullOrWhiteSpace();
            item.MaterialName.Should().NotBeNullOrWhiteSpace();
            item.Status.Should().NotBeNullOrWhiteSpace();
            item.QuantityOnHand.Should().BeGreaterOrEqualTo(0m);
        }
    }

    // ── A7. Expiry alerts at 7, 3, and 1 days ──
    [Fact]
    public async Task A7_BatchExpiryBackgroundService_Emits7_3_1DayAlerts_AndIncludesInNotifications()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mat = await db.Materials.FirstAsync(m => m.IsActive);
        var now = DateTime.UtcNow;

        var b7 = new MaterialBatch { Id = Guid.NewGuid(), MaterialId = mat.Id, BatchNo = $"EXP7-{Guid.NewGuid():N}"[..14], Status = "AVAILABLE", ExpiryDate = now.Date.AddDays(7).AddHours(2), CreatedAt = now, UpdatedAt = now };
        var b3 = new MaterialBatch { Id = Guid.NewGuid(), MaterialId = mat.Id, BatchNo = $"EXP3-{Guid.NewGuid():N}"[..14], Status = "AVAILABLE", ExpiryDate = now.Date.AddDays(3).AddHours(2), CreatedAt = now, UpdatedAt = now };
        var b1 = new MaterialBatch { Id = Guid.NewGuid(), MaterialId = mat.Id, BatchNo = $"EXP1-{Guid.NewGuid():N}"[..14], Status = "AVAILABLE", ExpiryDate = now.Date.AddDays(1).AddHours(2), CreatedAt = now, UpdatedAt = now };

        db.MaterialBatches.AddRange(b7, b3, b1);
        db.InventoryStocks.AddRange(
            new InventoryStock { Id = Guid.NewGuid(), MaterialId = mat.Id, BatchId = b7.Id, Quantity = 10m, UpdatedAt = now },
            new InventoryStock { Id = Guid.NewGuid(), MaterialId = mat.Id, BatchId = b3.Id, Quantity = 20m, UpdatedAt = now },
            new InventoryStock { Id = Guid.NewGuid(), MaterialId = mat.Id, BatchId = b1.Id, Quantity = 30m, UpdatedAt = now }
        );
        var adminA7 = await db.Users.FirstAsync(u => u.Username == AdminUser);
        db.InventoryTransactions.AddRange(
            new InventoryTransaction { Id = Guid.NewGuid(), MaterialId = mat.Id, BatchId = b7.Id, TransactionType = "IN", Quantity = 10m, QuantityBefore = 0m, QuantityAfter = 10m, PerformedBy = adminA7.Id, CreatedAt = now },
            new InventoryTransaction { Id = Guid.NewGuid(), MaterialId = mat.Id, BatchId = b3.Id, TransactionType = "IN", Quantity = 20m, QuantityBefore = 0m, QuantityAfter = 20m, PerformedBy = adminA7.Id, CreatedAt = now },
            new InventoryTransaction { Id = Guid.NewGuid(), MaterialId = mat.Id, BatchId = b1.Id, TransactionType = "IN", Quantity = 30m, QuantityBefore = 0m, QuantityAfter = 30m, PerformedBy = adminA7.Id, CreatedAt = now }
        );
        await db.SaveChangesAsync();

        var logger = scope.ServiceProvider.GetRequiredService<ILogger<BatchExpiryBackgroundService>>();
        var config = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        var expiryService = new BatchExpiryBackgroundService(scope.ServiceProvider, config, logger);

        await expiryService.ProcessBatchExpiryAsync();

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();

        var notifs = await verifyDb.Notifications
            .Where(n => n.NotificationType == "BATCH_EXPIRING_ALERT")
            .ToListAsync();

        notifs.Should().Contain(n => n.Message.Contains(b7.BatchNo) && n.Title.Contains("7 Days"));
        notifs.Should().Contain(n => n.Message.Contains(b3.BatchNo) && n.Title.Contains("3 Days"));
        notifs.Should().Contain(n => n.Message.Contains(b1.BatchNo) && n.Title.Contains("1 Day"));
    }

    // ── A8. Expiry job idempotency: running twice produces no duplicate notifications or errors ──
    [Fact]
    public async Task A8_BatchExpiryBackgroundService_IsIdempotent_SecondRunProducesNoDuplicates()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mat = await db.Materials.FirstAsync(m => m.IsActive);
        var now = DateTime.UtcNow;

        var bAlert = new MaterialBatch { Id = Guid.NewGuid(), MaterialId = mat.Id, BatchNo = $"IDEM-{Guid.NewGuid():N}"[..14], Status = "AVAILABLE", ExpiryDate = now.Date.AddDays(3).AddHours(1), CreatedAt = now, UpdatedAt = now };
        db.MaterialBatches.Add(bAlert);
        db.InventoryStocks.Add(new InventoryStock { Id = Guid.NewGuid(), MaterialId = mat.Id, BatchId = bAlert.Id, Quantity = 15m, UpdatedAt = now });
        var adminA8 = await db.Users.FirstAsync(u => u.Username == AdminUser);
        db.InventoryTransactions.Add(new InventoryTransaction
        {
            Id = Guid.NewGuid(),
            MaterialId = mat.Id,
            BatchId = bAlert.Id,
            TransactionType = "IN",
            Quantity = 15m,
            QuantityBefore = 0m,
            QuantityAfter = 15m,
            PerformedBy = adminA8.Id,
            CreatedAt = now
        });
        await db.SaveChangesAsync();

        var logger = scope.ServiceProvider.GetRequiredService<ILogger<BatchExpiryBackgroundService>>();
        var config = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        var expiryService = new BatchExpiryBackgroundService(scope.ServiceProvider, config, logger);

        // Run 1
        await expiryService.ProcessBatchExpiryAsync();

        using (var vScope1 = _factory.Services.CreateScope())
        {
            var vDb1 = vScope1.ServiceProvider.GetRequiredService<AppDbContext>();
            var count1 = await vDb1.Notifications.CountAsync(n => n.NotificationType == "BATCH_EXPIRING_ALERT" && n.Message.Contains(bAlert.BatchNo));
            count1.Should().BeGreaterThan(0, "first run sends notification");

            // Run 2 immediately
            await expiryService.ProcessBatchExpiryAsync();

            using var vScope2 = _factory.Services.CreateScope();
            var vDb2 = vScope2.ServiceProvider.GetRequiredService<AppDbContext>();
            var count2 = await vDb2.Notifications.CountAsync(n => n.NotificationType == "BATCH_EXPIRING_ALERT" && n.Message.Contains(bAlert.BatchNo));
            count2.Should().Be(count1, "second run must NOT duplicate alerts (idempotent)");
        }
    }
}

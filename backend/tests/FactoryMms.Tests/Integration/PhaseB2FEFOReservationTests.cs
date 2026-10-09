using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Approvals;
using FactoryMms.Application.DTOs.Checks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Gate;
using FactoryMms.Application.DTOs.Inventory;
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
using Npgsql;
using Xunit;

namespace FactoryMms.Tests.Integration;

public class PhaseB2FEFOReservationTests : IClassFixture<WebApplicationFactory<Program>>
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

    public PhaseB2FEFOReservationTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", "super_secret_jwt_key_factory_material_tracking_system_2026_secure!");
        Environment.SetEnvironmentVariable("SWAGGER_ENABLED", "true");

        _factory = factory;
        _jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    }

    private StringContent Json(object obj) =>
        new(JsonSerializer.Serialize(obj), Encoding.UTF8, "application/json");

    private async Task<HttpClient> AuthClientAsync(string username, string password)
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resp = await client.PostAsync("/api/v1/auth/login", Json(new { usernameOrEmail = username, password }));
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var token = doc.RootElement.GetProperty("data").GetProperty("accessToken").GetString();
        var authClient = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        authClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return authClient;
    }

    private async Task<Material> CreateIsolatedMaterialAsync(string prefix, decimal minStock = 10m)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var cat = await db.MaterialCategories.FirstAsync(c => c.IsActive);
        var unit = await db.Units.FirstAsync();

        var mat = new Material
        {
            Id = Guid.NewGuid(),
            MaterialCode = $"{prefix}-{Guid.NewGuid().ToString("N")[..6]}".ToUpper(),
            Name = $"Material {prefix}",
            CategoryId = cat.Id,
            UnitId = unit.Id,
            MinimumStock = minStock,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Materials.Add(mat);
        await db.SaveChangesAsync();
        return mat;
    }

    private async Task<(MaterialBatch Batch, InventoryStock Stock)> CreateBatchAndStockAsync(
        Guid materialId,
        string batchNo,
        decimal quantity,
        DateTime? expiryDate = null,
        string status = "AVAILABLE",
        DateTime? createdAt = null)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var batch = new MaterialBatch
        {
            Id = Guid.NewGuid(),
            MaterialId = materialId,
            BatchNo = batchNo,
            Status = status,
            ExpiryDate = expiryDate,
            CreatedAt = createdAt ?? DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.MaterialBatches.Add(batch);

        var stock = new InventoryStock
        {
            Id = Guid.NewGuid(),
            MaterialId = materialId,
            BatchId = batch.Id,
            Quantity = quantity,
            ReservedQuantity = 0m,
            UpdatedAt = DateTime.UtcNow
        };
        db.InventoryStocks.Add(stock);
        await db.SaveChangesAsync();

        if (quantity > 0)
        {
            var adminUser = await db.Users.FirstAsync();
            await db.Database.ExecuteSqlRawAsync(@"
                INSERT INTO inventory_transactions
                    (id, material_id, batch_id, location_id, transaction_type, quantity,
                     quantity_before, quantity_after, performed_by, created_at)
                VALUES
                    (gen_random_uuid(), {0}, {1}, NULL, 'IN', {2}, 0, {2}, {3}, NOW())
            ", materialId, batch.Id, quantity, adminUser.Id);
        }

        return (batch, stock);
    }

    // ── 1. Strict FEFO Ordering: Earliest Expiry First, Ties Broken By CreatedAt, No-Expiry Last, Partial & Multi-Batch ──
    [Fact]
    public async Task Item1_FEFO_Order_TiesBrokenByCreatedAt_NoExpiryLast_PartialAndMultiBatch()
    {
        var mat = await CreateIsolatedMaterialAsync("FEFO-ORD");
        var now = DateTime.UtcNow;

        // Batch C: Expiry in 3 days, 20 units (picked FIRST)
        var (bC, sC) = await CreateBatchAndStockAsync(mat.Id, "BATCH-3D", 20m, now.AddDays(3), createdAt: now.AddMinutes(-20));
        // Batch A: Expiry in 15 days, created earlier, 20 units (picked SECOND)
        var (bA, sA) = await CreateBatchAndStockAsync(mat.Id, "BATCH-15D-EARLY", 20m, now.AddDays(15), createdAt: now.AddMinutes(-10));
        // Batch B: Expiry in 15 days, created later, 20 units (picked THIRD - tie broken by CreatedAt)
        var (bB, sB) = await CreateBatchAndStockAsync(mat.Id, "BATCH-15D-LATE", 20m, now.AddDays(15), createdAt: now.AddMinutes(-5));
        // Batch D: No expiry, 50 units (picked LAST)
        var (bD, sD) = await CreateBatchAndStockAsync(mat.Id, "BATCH-NOEXP", 50m, null, createdAt: now.AddMinutes(-30));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync();

        // OUT request 1 for 50 units:
        // Needs 50:
        //  - 20 from Batch C (earliest expiry 3d) -> remaining 30
        //  - 20 from Batch A (15d expiry, older CreatedAt) -> remaining 10
        //  - 10 from Batch B (15d expiry, newer CreatedAt, partial allocation) -> remaining 0
        //  - 0 from Batch D (no expiry, not needed yet)
        var req1 = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-FEFO1-{Guid.NewGuid().ToString("N")[..6]}",
            RequestType = RequestType.Out,
            Status = RequestStatus.PendingApproval,
            RequestedBy = user.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        req1.RequestItems.Add(new RequestItem
        {
            Id = Guid.NewGuid(),
            RequestId = req1.Id,
            MaterialId = mat.Id,
            RequestedQuantity = 50m,
            CreatedAt = now
        });
        db.MaterialRequests.Add(req1);
        await db.SaveChangesAsync();

        var reservationService = scope.ServiceProvider.GetRequiredService<IBatchReservationService>();
        var allocs1 = await reservationService.AllocateFefoAsync(req1.Id, user.Id);

        allocs1.Should().HaveCount(3);
        // 1st: Batch C (earliest expiry, 20 units)
        allocs1[0].BatchId.Should().Be(bC.Id);
        allocs1[0].Quantity.Should().Be(20m);
        // 2nd: Batch A (15d, created earlier, 20 units)
        allocs1[1].BatchId.Should().Be(bA.Id);
        allocs1[1].Quantity.Should().Be(20m);
        // 3rd: Batch B (15d, created later, partial 10 units)
        allocs1[2].BatchId.Should().Be(bB.Id);
        allocs1[2].Quantity.Should().Be(10m);

        // Verify reserved quantities
        using (var verifyScope = _factory.Services.CreateScope())
        {
            var vDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await vDb.InventoryStocks.FindAsync(sC.Id))!.ReservedQuantity.Should().Be(20m);
            (await vDb.InventoryStocks.FindAsync(sA.Id))!.ReservedQuantity.Should().Be(20m);
            (await vDb.InventoryStocks.FindAsync(sB.Id))!.ReservedQuantity.Should().Be(10m);
            (await vDb.InventoryStocks.FindAsync(sD.Id))!.ReservedQuantity.Should().Be(0m);
        }

        // OUT request 2 for 25 units:
        // Needs 25:
        //  - 10 from Batch B (exhausting its remaining 10 units)
        //  - 15 from Batch D (no-expiry batch picked last, partial allocation of 15 out of 50)
        var req2 = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-FEFO2-{Guid.NewGuid().ToString("N")[..6]}",
            RequestType = RequestType.Out,
            Status = RequestStatus.PendingApproval,
            RequestedBy = user.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        req2.RequestItems.Add(new RequestItem
        {
            Id = Guid.NewGuid(),
            RequestId = req2.Id,
            MaterialId = mat.Id,
            RequestedQuantity = 25m,
            CreatedAt = now
        });
        db.MaterialRequests.Add(req2);
        await db.SaveChangesAsync();

        var allocs2 = await reservationService.AllocateFefoAsync(req2.Id, user.Id);
        allocs2.Should().HaveCount(2);
        allocs2[0].BatchId.Should().Be(bB.Id);
        allocs2[0].Quantity.Should().Be(10m);
        allocs2[1].BatchId.Should().Be(bD.Id);
        allocs2[1].Quantity.Should().Be(15m);

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var vDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await vDb.InventoryStocks.FindAsync(sB.Id))!.ReservedQuantity.Should().Be(20m);
            (await vDb.InventoryStocks.FindAsync(sD.Id))!.ReservedQuantity.Should().Be(15m);
        }
    }

    [Fact]
    public async Task B2_01_FEFO_AllocatesEarliestExpiryFirst_NoExpiryLast()
    {
        await Item1_FEFO_Order_TiesBrokenByCreatedAt_NoExpiryLast_PartialAndMultiBatch();
    }

    // ── 2. EXPIRED and QUARANTINE Batches Are Never Allocated ──
    [Fact]
    public async Task B2_02_ExpiredAndQuarantineBatches_NeverAllocated()
    {
        var mat = await CreateIsolatedMaterialAsync("EXCL-BATCH");
        var now = DateTime.UtcNow;

        var (bQuar, _) = await CreateBatchAndStockAsync(mat.Id, "B-QUAR", 50m, now.AddDays(10), status: "QUARANTINE");
        var (bExp, _) = await CreateBatchAndStockAsync(mat.Id, "B-EXP", 50m, now.AddDays(-2), status: "EXPIRED");
        var (bAvail, sAvail) = await CreateBatchAndStockAsync(mat.Id, "B-AVAIL", 10m, now.AddDays(20), status: "AVAILABLE");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync();

        // OUT request for 15 units: only 10 available in AVAILABLE batch -> should throw INSUFFICIENT_STOCK
        var req = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-INSUFF-{Guid.NewGuid().ToString("N")[..6]}",
            RequestType = RequestType.Out,
            Status = RequestStatus.PendingApproval,
            RequestedBy = user.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var item = new RequestItem
        {
            Id = Guid.NewGuid(),
            RequestId = req.Id,
            MaterialId = mat.Id,
            RequestedQuantity = 15m,
            CreatedAt = now
        };
        req.RequestItems.Add(item);
        db.MaterialRequests.Add(req);
        await db.SaveChangesAsync();

        var reservationService = scope.ServiceProvider.GetRequiredService<IBatchReservationService>();

        Func<Task> act = async () => await reservationService.AllocateFefoAsync(req.Id, user.Id);
        await act.Should().ThrowAsync<FactoryMms.Application.Exceptions.ConflictException>()
            .WithMessage("*INSUFFICIENT_STOCK*");
    }

    // ── 3. Manager Override With Reason Is Audited ──
    [Fact]
    public async Task B2_03_ManagerOverride_AuditedInAuditLogs()
    {
        var mat = await CreateIsolatedMaterialAsync("MGR-OVR");
        var now = DateTime.UtcNow;
        var (b, _) = await CreateBatchAndStockAsync(mat.Id, "B-OVR", 30m, now.AddDays(5));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var manager = await db.Users.FirstAsync(u => u.Roles.Any(r => r.Name == "MANAGER"));

        var req = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-OVR-{Guid.NewGuid().ToString("N")[..6]}",
            RequestType = RequestType.Out,
            Status = RequestStatus.PendingApproval,
            RequestedBy = manager.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var item = new RequestItem
        {
            Id = Guid.NewGuid(),
            RequestId = req.Id,
            MaterialId = mat.Id,
            RequestedQuantity = 10m,
            CreatedAt = now
        };
        req.RequestItems.Add(item);
        db.MaterialRequests.Add(req);
        await db.SaveChangesAsync();

        var reservationService = scope.ServiceProvider.GetRequiredService<IBatchReservationService>();
        await reservationService.AllocateFefoAsync(req.Id, manager.Id, overrideReason: "Urgent production dispatch override");

        using var verifyScope = _factory.Services.CreateScope();
        var vDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();

        var audit = await vDb.AuditLogs
            .FirstOrDefaultAsync(a => a.EntityId == req.Id && a.Action == "FEFO_OVERRIDE");
        audit.Should().NotBeNull();
        audit!.UserId.Should().Be(manager.Id);
        audit.NewValues.Should().Contain("Urgent production dispatch override");
    }

    // ── 4. Release On Rejection, Cancellation, and Expiry (Idempotent) ──
    [Fact]
    public async Task B2_04_ReleaseAllocations_DecrementsReserved_IdempotentOnRetry()
    {
        var mat = await CreateIsolatedMaterialAsync("REL-IDEMP");
        var now = DateTime.UtcNow;
        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "B-REL", 40m, now.AddDays(10));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync();

        var req = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-REL-{Guid.NewGuid().ToString("N")[..6]}",
            RequestType = RequestType.Out,
            Status = RequestStatus.PendingApproval,
            RequestedBy = user.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var item = new RequestItem
        {
            Id = Guid.NewGuid(),
            RequestId = req.Id,
            MaterialId = mat.Id,
            RequestedQuantity = 25m,
            CreatedAt = now
        };
        req.RequestItems.Add(item);
        db.MaterialRequests.Add(req);
        await db.SaveChangesAsync();

        var reservationService = scope.ServiceProvider.GetRequiredService<IBatchReservationService>();
        await reservationService.AllocateFefoAsync(req.Id, user.Id);

        // Verify reserved_quantity = 25
        using (var vScope = _factory.Services.CreateScope())
        {
            var vDb = vScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stockBefore = await vDb.InventoryStocks.FindAsync(s.Id);
            stockBefore!.ReservedQuantity.Should().Be(25m);
        }

        // Release 1st time (e.g. request cancelled)
        await reservationService.ReleaseAllocationsForRequestAsync(req.Id, "CANCELLED");

        using (var vScope = _factory.Services.CreateScope())
        {
            var vDb = vScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stockAfter = await vDb.InventoryStocks.FindAsync(s.Id);
            stockAfter!.ReservedQuantity.Should().Be(0m);
            stockAfter.AvailableQuantity.Should().Be(40m);

            var alloc = await vDb.RequestItemBatchAllocations.FirstAsync(a => a.RequestItemId == item.Id);
            alloc.Status.Should().Be("RELEASED");
            alloc.ReleaseReason.Should().Be("CANCELLED");
        }

        // Release 2nd time (idempotent retry) -> must succeed without error or negative reserved
        await reservationService.ReleaseAllocationsForRequestAsync(req.Id, "CANCELLED_AGAIN");

        using (var vScope = _factory.Services.CreateScope())
        {
            var vDb = vScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stockAfterRetry = await vDb.InventoryStocks.FindAsync(s.Id);
            stockAfterRetry!.ReservedQuantity.Should().Be(0m);
        }
    }

    // ── 5. Gate OUT Completion Consumes Allocations ──
    [Fact]
    public async Task B2_05_GateConfirmOut_ConsumesAllocations_UpdatesStockAndLedger()
    {
        var mat = await CreateIsolatedMaterialAsync("GATE-CONS");
        var now = DateTime.UtcNow;
        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "B-GATECONS", 50m, now.AddDays(20));

        // CreateBatchAndStockAsync already writes the initial IN transaction (0 -> 50)
        var (suppId, vehId, drvId, _) = await GetMasterIdsAsync();
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);

        // 1. Employee submits OUT request
        var createResp = await empClient.PostAsync("/api/v1/requests", Json(new CreateRequestDto
        {
            RequestType = "OUT",
            Destination = "Bakery Branch 1",
            VehicleId = vehId,
            DriverId = drvId,
            Reason = "B2 Gate consume test",
            Items = new List<RequestItemInputDto> { new() { MaterialId = mat.Id, RequestedQuantity = 20m } }
        }));
        createResp.EnsureSuccessStatusCode();
        var reqDto = (await ParseAsync<MaterialRequestDto>(createResp))!;
        await empClient.PostAsync($"/api/v1/requests/{reqDto.Id}/submit", null);

        // 2. Checker checks request
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        var checkResp = await checkerClient.PostAsync($"/api/v1/checks/{reqDto.Id}", Json(new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Remarks = "Inspection OK",
            Items = new List<CheckItemInputDto>
            {
                new() { RequestItemId = reqDto.Items[0].Id, ActualQuantity = 20m, PackagingIntact = true }
            }
        }));
        checkResp.EnsureSuccessStatusCode();

        // 3. Manager approves -> Triggers FEFO reservation
        // Fetch current RowVersion (incremented after submit+check transitions)
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var reqGetResp = await mgrClient.GetAsync($"/api/v1/requests/{reqDto.Id}");
        reqGetResp.EnsureSuccessStatusCode();
        var reqCurrent = (await ParseAsync<MaterialRequestDto>(reqGetResp))!;
        var approveResp = await mgrClient.PostAsync($"/api/v1/approvals/{reqDto.Id}", Json(new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "Approved for gate issue",
            RowVersion = reqCurrent.RowVersion
        }));
        approveResp.EnsureSuccessStatusCode();
        var approvedReqDto = (await ParseAsync<MaterialRequestDto>(approveResp))!;

        // Verify active allocation created and reserved_quantity = 20
        using (var vScope = _factory.Services.CreateScope())
        {
            var vDb = vScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stock = await vDb.InventoryStocks.FindAsync(s.Id);
            stock!.ReservedQuantity.Should().Be(20m);
            stock.AvailableQuantity.Should().Be(30m);

            var alloc = await vDb.RequestItemBatchAllocations
                .FirstOrDefaultAsync(a => a.RequestItemId == reqDto.Items[0].Id && a.Status == "ACTIVE");
            alloc.Should().NotBeNull();
            alloc!.Quantity.Should().Be(20m);
        }

        // 4. Gate confirms OUT — must supply current RowVersion from the approved request
        var gateClient = await AuthClientAsync(GateUser, GatePass);
        var confirmResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = reqDto.RequestNo,
            RowVersion = approvedReqDto.RowVersion,
            ScanMethod = "MANUAL",
            Items = new List<ConfirmGateItemDto>
            {
                new() { RequestItemId = reqDto.Items[0].Id, ConfirmedQuantity = 20m }
            }
        }));
        confirmResp.EnsureSuccessStatusCode();

        // Verify stock decremented (50 - 20 = 30), reserved decremented (20 - 20 = 0), allocation CONSUMED
        using (var finalScope = _factory.Services.CreateScope())
        {
            var fDb = finalScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stockFinal = await fDb.InventoryStocks.FindAsync(s.Id);
            stockFinal!.Quantity.Should().Be(30m);
            stockFinal.ReservedQuantity.Should().Be(0m);
            stockFinal.AvailableQuantity.Should().Be(30m);

            var allocFinal = await fDb.RequestItemBatchAllocations
                .FirstOrDefaultAsync(a => a.RequestItemId == reqDto.Items[0].Id);
            allocFinal!.Status.Should().Be("CONSUMED");

            var txOut = await fDb.InventoryTransactions
                .FirstOrDefaultAsync(t => t.RequestId == reqDto.Id && t.TransactionType == "OUT");
            txOut.Should().NotBeNull();
            txOut!.Quantity.Should().Be(20m);
            txOut.QuantityBefore.Should().Be(50m);
            txOut.QuantityAfter.Should().Be(30m);
        }
    }

    // ── 6. Gate Blocks When Allocated Batch Turned Expired ──
    [Fact]
    public async Task B2_06_GateConfirmOut_BlocksWhenBatchExpired_RevertsToPendingApproval()
    {
        var mat = await CreateIsolatedMaterialAsync("GATE-EXP");
        var now = DateTime.UtcNow;
        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "B-WILL-EXP", 40m, now.AddHours(2));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync();
        var gateOp = await db.Users.FirstAsync(u => u.Roles.Any(r => r.Name == "GATE_OPERATOR"));

        var req = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-BLK-{Guid.NewGuid().ToString("N")[..6]}",
            RequestType = RequestType.Out,
            Status = RequestStatus.ReadyForGate,
            RequestedBy = user.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var item = new RequestItem
        {
            Id = Guid.NewGuid(),
            RequestId = req.Id,
            MaterialId = mat.Id,
            RequestedQuantity = 20m,
            ActualQuantity = 20m,
            CreatedAt = now
        };
        req.RequestItems.Add(item);
        db.MaterialRequests.Add(req);

        // Pre-allocate batch
        var alloc = new RequestItemBatchAllocation
        {
            Id = Guid.NewGuid(),
            RequestItemId = item.Id,
            BatchId = b.Id,
            StockId = s.Id,
            Quantity = 20m,
            Status = "ACTIVE",
            AllocatedAt = now,
            CreatedAt = now
        };
        db.RequestItemBatchAllocations.Add(alloc);
        s.ReservedQuantity = 20m;
        await db.SaveChangesAsync();

        // Now simulate batch expiry before gate confirms
        // Reload batch in the outer context (the returned 'b' entity is from a disposed inner scope)
        var bInDb = await db.MaterialBatches.FindAsync(b.Id);
        bInDb!.Status = "EXPIRED";
        await db.SaveChangesAsync();

        // Gate confirmation attempt via service
        var gateService = scope.ServiceProvider.GetRequiredService<IGateWorkflowService>();
        var confirmDto = new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            ScanMethod = "MANUAL",
            Items = new List<ConfirmGateItemDto>
            {
                new() { RequestItemId = item.Id, ConfirmedQuantity = 20m }
            }
        };

        Func<Task> act = async () => await gateService.ConfirmAsync(confirmDto, gateOp.Id, "127.0.0.1");
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*GATE_OUT_BLOCKED*expired*");

        // Verify request was reverted to PENDING_APPROVAL and allocations RELEASED
        using var vScope = _factory.Services.CreateScope();
        var vDb = vScope.ServiceProvider.GetRequiredService<AppDbContext>();

        var recheckReq = await vDb.MaterialRequests.FindAsync(req.Id);
        recheckReq!.Status.Should().Be(RequestStatus.PendingApproval);

        var recheckAlloc = await vDb.RequestItemBatchAllocations.FindAsync(alloc.Id);
        recheckAlloc!.Status.Should().Be("RELEASED");

        var recheckStock = await vDb.InventoryStocks.FindAsync(s.Id);
        recheckStock!.ReservedQuantity.Should().Be(0m);

        var audit = await vDb.AuditLogs.FirstOrDefaultAsync(a => a.EntityId == req.Id && a.Action == "GATE_OUT_BLOCKED_BATCH_EXPIRED");
        audit.Should().NotBeNull("blocking gate OUT due to expired batch must be audited");
    }

    // ── 7. Batch Expiry Sweep Releases Allocations & Reverts Requests ──
    [Fact]
    public async Task B2_07_BatchExpirySweep_ReleasesActiveAllocations_RevertsReadyRequests()
    {
        var mat = await CreateIsolatedMaterialAsync("SWEEP-REL");
        var now = DateTime.UtcNow;

        // Batch already expired past ExpiryDate
        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "B-SWEEP", 30m, now.AddDays(-1));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync();

        var req = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-SWP-{Guid.NewGuid().ToString("N")[..6]}",
            RequestType = RequestType.Out,
            Status = RequestStatus.ReadyForGate,
            RequestedBy = user.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var item = new RequestItem
        {
            Id = Guid.NewGuid(),
            RequestId = req.Id,
            MaterialId = mat.Id,
            RequestedQuantity = 15m,
            CreatedAt = now
        };
        req.RequestItems.Add(item);
        db.MaterialRequests.Add(req);

        var alloc = new RequestItemBatchAllocation
        {
            Id = Guid.NewGuid(),
            RequestItemId = item.Id,
            BatchId = b.Id,
            StockId = s.Id,
            Quantity = 15m,
            Status = "ACTIVE",
            AllocatedAt = now,
            CreatedAt = now
        };
        db.RequestItemBatchAllocations.Add(alloc);
        s.ReservedQuantity = 15m;
        await db.SaveChangesAsync();

        // Run batch expiry sweep
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<BatchExpiryBackgroundService>>();
        var config = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        var expiryService = new BatchExpiryBackgroundService(scope.ServiceProvider, config, logger);

        await expiryService.ProcessBatchExpiryAsync();

        // Verify request reverted to PENDING_APPROVAL and allocations released
        using var vScope = _factory.Services.CreateScope();
        var vDb = vScope.ServiceProvider.GetRequiredService<AppDbContext>();

        var recheckReq = await vDb.MaterialRequests.FindAsync(req.Id);
        recheckReq!.Status.Should().Be(RequestStatus.PendingApproval);

        var recheckAlloc = await vDb.RequestItemBatchAllocations.FindAsync(alloc.Id);
        recheckAlloc!.Status.Should().Be("RELEASED");

        var recheckStock = await vDb.InventoryStocks.FindAsync(s.Id);
        recheckStock!.ReservedQuantity.Should().Be(0m);
    }

    // ── 8. Reconciliation Detects RESERVATION_DRIFT (reserved != active allocs) and RESERVATION_EXCESS (reserved > quantity) ──
    [Fact]
    public async Task Item8_Reconciliation_DetectsReservedMismatchActiveAllocations_And_ExcessOverQuantity()
    {
        var mat = await CreateIsolatedMaterialAsync("RECON-DRIFT");
        var now = DateTime.UtcNow;

        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "B-DRIFT", 50m, now.AddDays(10));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync();
        var invService = scope.ServiceProvider.GetRequiredService<IInventoryService>();

        // Part 1: reserved_quantity (15) != sum of active allocations (0) -> RESERVATION_DRIFT
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE inventory_stock SET reserved_quantity = 15 WHERE id = {0};", s.Id);

        var result1 = await invService.ReconcileInventoryAsync(user.Id, "127.0.0.1");
        result1.Problems.Should().Contain(p => p.MaterialId == mat.Id && p.ProblemType == "RESERVATION_DRIFT");

        // Part 2: reserved_quantity (60) > quantity (50) -> RESERVATION_EXCESS
        try
        {
            await db.Database.ExecuteSqlRawAsync(@"
                DO $$
                DECLARE
                    r RECORD;
                BEGIN
                    FOR r IN (
                        SELECT conname 
                        FROM pg_constraint 
                        WHERE conrelid = 'inventory_stock'::regclass 
                          AND contype = 'c' 
                          AND pg_get_constraintdef(oid) LIKE '%reserved_quantity%'
                    ) LOOP
                        EXECUTE 'ALTER TABLE inventory_stock DROP CONSTRAINT ' || quote_ident(r.conname);
                    END LOOP;
                END $$;");

            await db.Database.ExecuteSqlRawAsync(
                "UPDATE inventory_stock SET reserved_quantity = 60 WHERE id = {0};", s.Id);

            var result2 = await invService.ReconcileInventoryAsync(user.Id, "127.0.0.1");
            result2.Problems.Should().Contain(p => p.MaterialId == mat.Id && p.ProblemType == "RESERVATION_EXCESS");
        }
        finally
        {
            // Reset reserved_quantity to 0 and re-add constraint
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE inventory_stock SET reserved_quantity = 0 WHERE id = {0};", s.Id);
            await db.Database.ExecuteSqlRawAsync(
                "ALTER TABLE inventory_stock DROP CONSTRAINT IF EXISTS inventory_stock_check;");
            await db.Database.ExecuteSqlRawAsync(
                "ALTER TABLE inventory_stock ADD CONSTRAINT inventory_stock_check CHECK (reserved_quantity >= 0 AND quantity >= reserved_quantity);");
        }
    }

    [Fact]
    public async Task B2_08_Reconciliation_DetectsReservationExcessAndDrift()
    {
        await Item8_Reconciliation_DetectsReservedMismatchActiveAllocations_And_ExcessOverQuantity();
    }

    // ── 9. Gate Lookup Returns Allocated Batches With Dates and Expiry ──
    [Fact]
    public async Task B2_09_GateLookup_ShowsAllocatedBatchesWithDatesAndExpiry()
    {
        var mat = await CreateIsolatedMaterialAsync("GATE-LOOKUP");
        var now = DateTime.UtcNow;
        var expDate = now.AddDays(45);
        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "BATCH-PASS-1", 40m, expDate);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync();

        var req = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"PASS-{Guid.NewGuid().ToString("N")[..6]}",
            RequestType = RequestType.Out,
            Status = RequestStatus.ReadyForGate,
            RequestedBy = user.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var item = new RequestItem
        {
            Id = Guid.NewGuid(),
            RequestId = req.Id,
            MaterialId = mat.Id,
            RequestedQuantity = 20m,
            ActualQuantity = 20m,
            CreatedAt = now
        };
        req.RequestItems.Add(item);
        db.MaterialRequests.Add(req);

        var alloc = new RequestItemBatchAllocation
        {
            Id = Guid.NewGuid(),
            RequestItemId = item.Id,
            BatchId = b.Id,
            StockId = s.Id,
            Quantity = 20m,
            Status = "ACTIVE",
            AllocatedAt = now,
            CreatedAt = now
        };
        db.RequestItemBatchAllocations.Add(alloc);
        s.ReservedQuantity = 20m;
        await db.SaveChangesAsync();

        var gateService = scope.ServiceProvider.GetRequiredService<IGateWorkflowService>();
        var lookup = await gateService.LookupByRequestNoAsync(req.RequestNo);

        lookup.Should().NotBeNull();
        lookup.Items.Should().NotBeNull();
        lookup.Items!.Should().HaveCount(1);
        lookup.Items![0].AllocatedBatches.Should().HaveCount(1);
        lookup.Items![0].AllocatedBatches[0].BatchNo.Should().Be("BATCH-PASS-1");
        lookup.Items![0].AllocatedBatches[0].AllocatedQuantity.Should().Be(20m);
        lookup.Items![0].AllocatedBatches[0].ExpiryDate.Should().BeCloseTo(expDate, TimeSpan.FromSeconds(5));
    }

    // ── 10. Check constraint: Violating reserved_quantity throws PostgresException ──
    [Fact]
    public async Task B2_10_CheckConstraint_ViolatingReservedOrQuantityThrowsDbUpdateException()
    {
        var mat = await CreateIsolatedMaterialAsync("CHK-CST");
        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "B-CHK", 50m, DateTime.UtcNow.AddDays(10));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Attempt 1: reserved_quantity > quantity (violates quantity >= reserved_quantity)
        Func<Task> act1 = async () =>
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE inventory_stock SET reserved_quantity = 60 WHERE id = {0};", s.Id);
        };
        await act1.Should().ThrowAsync<PostgresException>()
            .Where(e => e.SqlState == "23514"); // check_violation

        // Attempt 2: reserved_quantity < 0 (violates reserved_quantity >= 0)
        Func<Task> act2 = async () =>
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE inventory_stock SET reserved_quantity = -5 WHERE id = {0};", s.Id);
        };
        await act2.Should().ThrowAsync<PostgresException>()
            .Where(e => e.SqlState == "23514"); // check_violation
    }

    // ── 11. Manager Cancel of ReadyForGate releases reservations ──
    [Fact]
    public async Task B2_11_ManagerCancel_ReadyForGate_ReleasesReservations()
    {
        var mat = await CreateIsolatedMaterialAsync("MGR-CNC");
        var now = DateTime.UtcNow;
        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "B-CNC", 50m, now.AddDays(10));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var emp = await db.Users.FirstAsync(u => u.Roles.Any(r => r.Name == "EMPLOYEE"));
        var mgr = await db.Users.FirstAsync(u => u.Roles.Any(r => r.Name == "MANAGER"));

        var req = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-CNC-{Guid.NewGuid():N}"[..18],
            RequestType = RequestType.Out,
            Status = RequestStatus.ReadyForGate,
            RequestedBy = emp.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var item = new RequestItem
        {
            Id = Guid.NewGuid(),
            RequestId = req.Id,
            MaterialId = mat.Id,
            RequestedQuantity = 20m,
            ActualQuantity = 20m,
            CreatedAt = now
        };
        req.RequestItems.Add(item);
        db.MaterialRequests.Add(req);

        var alloc = new RequestItemBatchAllocation
        {
            Id = Guid.NewGuid(),
            RequestItemId = item.Id,
            BatchId = b.Id,
            StockId = s.Id,
            Quantity = 20m,
            Status = "ACTIVE",
            AllocatedAt = now,
            CreatedAt = now
        };
        db.RequestItemBatchAllocations.Add(alloc);
        s.ReservedQuantity = 20m;
        await db.SaveChangesAsync();

        var reqWorkflowService = scope.ServiceProvider.GetRequiredService<IRequestWorkflowService>();
        await reqWorkflowService.CancelAsync(mgr.Id, req.Id, new CancelRequestDto { Reason = "Manager cancelled ReadyForGate request" });

        using var verifyScope = _factory.Services.CreateScope();
        var vDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var vReq = await vDb.MaterialRequests.FindAsync(req.Id);
        vReq!.Status.Should().Be(RequestStatus.Cancelled);

        var vAlloc = await vDb.RequestItemBatchAllocations.FindAsync(alloc.Id);
        vAlloc!.Status.Should().Be("RELEASED");

        var vStock = await vDb.InventoryStocks.FindAsync(s.Id);
        vStock!.ReservedQuantity.Should().Be(0m);
    }

    // ── 12. Request expiry job releases reservations ──
    [Fact]
    public async Task B2_12_RequestExpiryJob_ReleasesReservations()
    {
        var mat = await CreateIsolatedMaterialAsync("EXP-JOB");
        var now = DateTime.UtcNow;
        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "B-EXPJ", 40m, now.AddDays(15));

        Guid reqId;
        Guid allocId;

        using (var setupScope = _factory.Services.CreateScope())
        {
            var db = setupScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.FirstAsync();

            var req = new MaterialRequest
            {
                Id = Guid.NewGuid(),
                RequestNo = $"REQ-EXPJ-{Guid.NewGuid():N}"[..18],
                RequestType = RequestType.Out,
                Status = RequestStatus.ReadyForGate,
                ExpiresAt = now.AddHours(-1),
                RequestedBy = user.Id,
                RequestedAt = now.AddDays(-2),
                CreatedAt = now.AddDays(-2),
                UpdatedAt = now
            };
            var item = new RequestItem
            {
                Id = Guid.NewGuid(),
                RequestId = req.Id,
                MaterialId = mat.Id,
                RequestedQuantity = 15m,
                ActualQuantity = 15m,
                CreatedAt = now
            };
            req.RequestItems.Add(item);
            db.MaterialRequests.Add(req);

            var alloc = new RequestItemBatchAllocation
            {
                Id = Guid.NewGuid(),
                RequestItemId = item.Id,
                BatchId = b.Id,
                StockId = s.Id,
                Quantity = 15m,
                Status = "ACTIVE",
                AllocatedAt = now,
                CreatedAt = now
            };
            db.RequestItemBatchAllocations.Add(alloc);

            var sInDb = await db.InventoryStocks.FindAsync(s.Id);
            sInDb!.ReservedQuantity = 15m;
            await db.SaveChangesAsync();

            reqId = req.Id;
            allocId = alloc.Id;
        }

        using var jobScope = _factory.Services.CreateScope();
        var config = jobScope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        var logger = jobScope.ServiceProvider.GetRequiredService<ILogger<RequestExpiryBackgroundService>>();
        var expiryService = new RequestExpiryBackgroundService(_factory.Services, config, logger);

        await expiryService.ExpireStaleRequestsAsync();

        using var verifyScope = _factory.Services.CreateScope();
        var vDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var vReq = await vDb.MaterialRequests.FindAsync(reqId);
        vReq!.Status.Should().Be(RequestStatus.Expired);

        var vAlloc = await vDb.RequestItemBatchAllocations.FindAsync(allocId);
        vAlloc!.Status.Should().Be("RELEASED");

        var vStock = await vDb.InventoryStocks.FindAsync(s.Id);
        vStock!.ReservedQuantity.Should().Be(0m);
    }

    // ── 13. Gate variance revert releases reservations ──
    [Fact]
    public async Task B2_13_GateVarianceRevert_ReleasesReservations()
    {
        var mat = await CreateIsolatedMaterialAsync("VAR-REV");
        var now = DateTime.UtcNow;
        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "B-VAR", 50m, now.AddDays(20));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync();
        var gateOp = await db.Users.FirstAsync(u => u.Roles.Any(r => r.Name == "GATE_OPERATOR"));

        var req = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-VAR-{Guid.NewGuid():N}"[..18],
            RequestType = RequestType.Out,
            Status = RequestStatus.ReadyForGate,
            RequestedBy = user.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var item = new RequestItem
        {
            Id = Guid.NewGuid(),
            RequestId = req.Id,
            MaterialId = mat.Id,
            RequestedQuantity = 25m,
            ActualQuantity = 25m,
            CreatedAt = now
        };
        req.RequestItems.Add(item);
        db.MaterialRequests.Add(req);

        var alloc = new RequestItemBatchAllocation
        {
            Id = Guid.NewGuid(),
            RequestItemId = item.Id,
            BatchId = b.Id,
            StockId = s.Id,
            Quantity = 25m,
            Status = "ACTIVE",
            AllocatedAt = now,
            CreatedAt = now
        };
        db.RequestItemBatchAllocations.Add(alloc);
        s.ReservedQuantity = 25m;
        await db.SaveChangesAsync();

        var gateService = scope.ServiceProvider.GetRequiredService<IGateWorkflowService>();
        var confirmDto = new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            ScanMethod = "MANUAL",
            Remarks = "Gate count 20, 5 units short — variance revert expected",
            Items = new List<ConfirmGateItemDto>
            {
                new() { RequestItemId = item.Id, ConfirmedQuantity = 20m }
            }
        };

        try
        {
            await gateService.ConfirmAsync(confirmDto, gateOp.Id, "127.0.0.1");
        }
        catch (FactoryMms.Application.Exceptions.GateVarianceException)
        {
            // Expected: GateWorkflowService throws GateVarianceException on variance revert
        }

        using var verifyScope = _factory.Services.CreateScope();
        var vDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var vReq = await vDb.MaterialRequests.FindAsync(req.Id);
        vReq!.Status.Should().Be(RequestStatus.PendingApproval);

        var vAlloc = await vDb.RequestItemBatchAllocations.FindAsync(alloc.Id);
        vAlloc!.Status.Should().Be("RELEASED");

        var vStock = await vDb.InventoryStocks.FindAsync(s.Id);
        vStock!.ReservedQuantity.Should().Be(0m);
    }

    // ── 14. Rejection after approval releases reservations ──
    [Fact]
    public async Task B2_14_RejectionAfterApproval_ReleasesReservations()
    {
        var mat = await CreateIsolatedMaterialAsync("REJ-AFT");
        var now = DateTime.UtcNow;
        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "B-REJ", 50m, now.AddDays(20));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync(u => u.Roles.Any(r => r.Name == "EMPLOYEE"));
        var mgr = await db.Users.FirstAsync(u => u.Roles.Any(r => r.Name == "MANAGER"));

        var req = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-REJ-{Guid.NewGuid():N}"[..18],
            RequestType = RequestType.Out,
            Status = RequestStatus.PendingApproval,
            RequestedBy = user.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var item = new RequestItem
        {
            Id = Guid.NewGuid(),
            RequestId = req.Id,
            MaterialId = mat.Id,
            RequestedQuantity = 30m,
            ActualQuantity = 30m,
            CreatedAt = now
        };
        req.RequestItems.Add(item);
        db.MaterialRequests.Add(req);

        var alloc = new RequestItemBatchAllocation
        {
            Id = Guid.NewGuid(),
            RequestItemId = item.Id,
            BatchId = b.Id,
            StockId = s.Id,
            Quantity = 30m,
            Status = "ACTIVE",
            AllocatedAt = now,
            CreatedAt = now
        };
        db.RequestItemBatchAllocations.Add(alloc);
        s.ReservedQuantity = 30m;
        await db.SaveChangesAsync();

        var approvalService = scope.ServiceProvider.GetRequiredService<IApprovalWorkflowService>();
        await approvalService.SubmitApprovalAsync(req.Id, new SubmitApprovalDto
        {
            Action = "REJECTED",
            Remarks = "Revoking approval before gate issue",
            RowVersion = req.RowVersion
        }, mgr.Id, "127.0.0.1");

        using var verifyScope = _factory.Services.CreateScope();
        var vDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var vReq = await vDb.MaterialRequests.FindAsync(req.Id);
        vReq!.Status.Should().Be(RequestStatus.RejectedApproval);

        var vAlloc = await vDb.RequestItemBatchAllocations.FindAsync(alloc.Id);
        vAlloc!.Status.Should().Be("RELEASED");

        var vStock = await vDb.InventoryStocks.FindAsync(s.Id);
        vStock!.ReservedQuantity.Should().Be(0m);
    }

    // ── 15. Idempotent release: double-call does not over-release ──
    [Fact]
    public async Task B2_15_IdempotentRelease_DoubleCallDoesNotOverRelease()
    {
        var mat = await CreateIsolatedMaterialAsync("IDEM-REL");
        var now = DateTime.UtcNow;
        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "B-IDEM", 50m, now.AddDays(20));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync();

        var req = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-IDEMR-{Guid.NewGuid():N}"[..18],
            RequestType = RequestType.Out,
            Status = RequestStatus.ReadyForGate,
            RequestedBy = user.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var item = new RequestItem
        {
            Id = Guid.NewGuid(),
            RequestId = req.Id,
            MaterialId = mat.Id,
            RequestedQuantity = 20m,
            ActualQuantity = 20m,
            CreatedAt = now
        };
        req.RequestItems.Add(item);
        db.MaterialRequests.Add(req);

        var alloc = new RequestItemBatchAllocation
        {
            Id = Guid.NewGuid(),
            RequestItemId = item.Id,
            BatchId = b.Id,
            StockId = s.Id,
            Quantity = 20m,
            Status = "ACTIVE",
            AllocatedAt = now,
            CreatedAt = now
        };
        db.RequestItemBatchAllocations.Add(alloc);
        s.ReservedQuantity = 20m;
        await db.SaveChangesAsync();

        var resService = scope.ServiceProvider.GetRequiredService<IBatchReservationService>();

        // Call 1
        await resService.ReleaseAllocationsForRequestAsync(req.Id, "CALL_1");

        // Call 2
        await resService.ReleaseAllocationsForRequestAsync(req.Id, "CALL_2");

        using var verifyScope = _factory.Services.CreateScope();
        var vDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var vStock = await vDb.InventoryStocks.FindAsync(s.Id);
        vStock!.ReservedQuantity.Should().Be(0m, "must never be negative or decremented twice");
    }

    // ── 16. Concurrency: Two simultaneous approvals, total reserved never exceeds available ──
    [Fact]
    public async Task B2_16_ConcurrentApprovals_TotalReservedNeverExceedsAvailable()
    {
        var mat = await CreateIsolatedMaterialAsync("CONC-APP");
        var now = DateTime.UtcNow;
        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "B-CONC", 25m, now.AddDays(10));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync();

        var req1 = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-C1-{Guid.NewGuid():N}"[..18],
            RequestType = RequestType.Out,
            Status = RequestStatus.PendingApproval,
            RequestedBy = user.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var item1 = new RequestItem { Id = Guid.NewGuid(), RequestId = req1.Id, MaterialId = mat.Id, RequestedQuantity = 20m, CreatedAt = now };
        req1.RequestItems.Add(item1);

        var req2 = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-C2-{Guid.NewGuid():N}"[..18],
            RequestType = RequestType.Out,
            Status = RequestStatus.PendingApproval,
            RequestedBy = user.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var item2 = new RequestItem { Id = Guid.NewGuid(), RequestId = req2.Id, MaterialId = mat.Id, RequestedQuantity = 20m, CreatedAt = now };
        req2.RequestItems.Add(item2);

        db.MaterialRequests.AddRange(req1, req2);
        await db.SaveChangesAsync();

        using var scope1 = _factory.Services.CreateScope();
        using var scope2 = _factory.Services.CreateScope();
        var res1 = scope1.ServiceProvider.GetRequiredService<IBatchReservationService>();
        var res2 = scope2.ServiceProvider.GetRequiredService<IBatchReservationService>();

        var task1 = Task.Run(async () =>
        {
            try { await res1.AllocateFefoAsync(req1.Id, user.Id); return true; }
            catch { return false; }
        });

        var task2 = Task.Run(async () =>
        {
            try { await res2.AllocateFefoAsync(req2.Id, user.Id); return true; }
            catch { return false; }
        });

        var results = await Task.WhenAll(task1, task2);

        // Exactly one should succeed, one should fail due to insufficient stock (20 + 20 > 25)
        results.Count(r => r).Should().Be(1);
        results.Count(r => !r).Should().Be(1);

        using var verifyScope = _factory.Services.CreateScope();
        var vDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var vStock = await vDb.InventoryStocks.FindAsync(s.Id);
        vStock!.ReservedQuantity.Should().Be(20m);
        vStock.ReservedQuantity.Should().BeLessThanOrEqualTo(vStock.Quantity);
    }

    // ── 17. Re-approval after variance revert allocates from scratch ──
    [Fact]
    public async Task B2_17_ReApproval_AfterVarianceRevert_AllocatesFromScratch()
    {
        var mat = await CreateIsolatedMaterialAsync("RE-APP");
        var now = DateTime.UtcNow;
        var (b1, s1) = await CreateBatchAndStockAsync(mat.Id, "B-REAPP1", 30m, now.AddDays(5));
        var (b2, s2) = await CreateBatchAndStockAsync(mat.Id, "B-REAPP2", 30m, now.AddDays(15));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync(u => u.Roles.Any(r => r.Name == "EMPLOYEE"));
        var mgr = await db.Users.FirstAsync(u => u.Roles.Any(r => r.Name == "MANAGER"));
        var gateOp = await db.Users.FirstAsync(u => u.Roles.Any(r => r.Name == "GATE_OPERATOR"));

        var req = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-REAPP-{Guid.NewGuid():N}"[..18],
            RequestType = RequestType.Out,
            Status = RequestStatus.PendingApproval,
            RequestedBy = user.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var item = new RequestItem { Id = Guid.NewGuid(), RequestId = req.Id, MaterialId = mat.Id, RequestedQuantity = 20m, CreatedAt = now };
        req.RequestItems.Add(item);
        db.MaterialRequests.Add(req);
        await db.SaveChangesAsync();

        var appService = scope.ServiceProvider.GetRequiredService<IApprovalWorkflowService>();
        var approvedDto = await appService.SubmitApprovalAsync(req.Id, new SubmitApprovalDto { Action = "APPROVED", Remarks = "Approve 1", RowVersion = req.RowVersion }, mgr.Id, "127.0.0.1");

        // Gate variance revert
        var gateService = scope.ServiceProvider.GetRequiredService<IGateWorkflowService>();
        try
        {
            await gateService.ConfirmAsync(new ConfirmGateDto
            {
                RequestNo = req.RequestNo,
                RowVersion = approvedDto.RowVersion,
                ScanMethod = "MANUAL",
                Remarks = "Gate count 10, half of approved quantity — variance revert expected",
                Items = new List<ConfirmGateItemDto> { new() { RequestItemId = item.Id, ConfirmedQuantity = 10m } }
            }, gateOp.Id, "127.0.0.1");
        }
        catch (FactoryMms.Application.Exceptions.GateVarianceException)
        {
            // Expected: GateWorkflowService throws GateVarianceException on variance revert
        }

        // Verify reverted to PendingApproval and reservations cleared
        using (var vScope = _factory.Services.CreateScope())
        {
            var vDb = vScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var s1Check = await vDb.InventoryStocks.FindAsync(s1.Id);
            s1Check!.ReservedQuantity.Should().Be(0m);
        }

        // Re-approve from scratch
        using var appScope2 = _factory.Services.CreateScope();
        var appService2 = appScope2.ServiceProvider.GetRequiredService<IApprovalWorkflowService>();
        var db2 = appScope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var currentReq = await db2.MaterialRequests.FindAsync(req.Id);

        await appService2.SubmitApprovalAsync(req.Id, new SubmitApprovalDto { Action = "APPROVED", Remarks = "Re-approved after variance", RowVersion = currentReq!.RowVersion }, mgr.Id, "127.0.0.1");

        using var verifyScope = _factory.Services.CreateScope();
        var vDb2 = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var vAlloc = await vDb2.RequestItemBatchAllocations.Where(a => a.RequestItemId == item.Id && a.Status == "ACTIVE").ToListAsync();
        vAlloc.Should().HaveCount(1);
        vAlloc[0].BatchId.Should().Be(b1.Id);
        vAlloc[0].Quantity.Should().Be(20m);

        var vStock1 = await vDb2.InventoryStocks.FindAsync(s1.Id);
        vStock1!.ReservedQuantity.Should().Be(20m);
    }

    // ── 18. Reconciliation detects reserved_quantity != sum(ACTIVE allocations) ──
    [Fact]
    public async Task B2_18_Reconciliation_DetectsReservedQuantityDriftVsActiveAllocations()
    {
        var mat = await CreateIsolatedMaterialAsync("REC-RES");
        var now = DateTime.UtcNow;
        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "B-RECRES", 50m, now.AddDays(20));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var admin = await db.Users.FirstAsync(u => u.Roles.Any(r => r.Name == "ADMIN"));

        await db.Database.ExecuteSqlRawAsync(
            "UPDATE inventory_stock SET reserved_quantity = 8 WHERE id = {0};", s.Id);

        var invService = scope.ServiceProvider.GetRequiredService<IInventoryService>();
        var reconResult = await invService.ReconcileInventoryAsync(admin.Id, "127.0.0.1");

        reconResult.Status.Should().Be("MISMATCHES");
        reconResult.Problems.Should().Contain(p => p.ProblemType == "RESERVATION_DRIFT" && p.MaterialId == mat.Id);
    }

    // ── 19. Low-stock uses available non-expired/non-quarantined/non-reserved ──
    [Fact]
    public async Task B2_19_LowStockCalculation_ExcludesReservedExpiredAndQuarantined()
    {
        var mat = await CreateIsolatedMaterialAsync("LOW-CALC", minStock: 30m);
        var now = DateTime.UtcNow;

        var (b1, s1) = await CreateBatchAndStockAsync(mat.Id, "B-LC1", 50m, now.AddDays(30));
        using (var setupScope = _factory.Services.CreateScope())
        {
            var sDb = setupScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var sRow = await sDb.InventoryStocks.FindAsync(s1.Id);
            sRow!.ReservedQuantity = 20m;
            await sDb.SaveChangesAsync();
        }

        var (b2, s2) = await CreateBatchAndStockAsync(mat.Id, "B-LC2", 15m, now.AddDays(-2), status: "EXPIRED");
        var (b3, s3) = await CreateBatchAndStockAsync(mat.Id, "B-LC3", 10m, now.AddDays(15), status: "QUARANTINE");

        using var scope = _factory.Services.CreateScope();
        var invService = scope.ServiceProvider.GetRequiredService<IInventoryService>();

        var stockList = await invService.GetStockListAsync(new StockFilterParams { Search = mat.MaterialCode });
        stockList.Items.Should().NotBeEmpty();

        var item = stockList.Items.First(i => i.MaterialId == mat.Id);
        item.QuantityOnHand.Should().Be(75m);
        item.AvailableQuantity.Should().Be(30m);
    }

    // ── 20. Gate-block-on-expired-allocation returns HTTP 409 through the API ──
    [Fact]
    public async Task B2_20_GateConfirm_ExpiredAllocatedBatch_Returns409ThroughApi()
    {
        var mat = await CreateIsolatedMaterialAsync("GATE-API-EXP");
        var now = DateTime.UtcNow;
        var (b, s) = await CreateBatchAndStockAsync(mat.Id, "B-APIEXP", 40m, now.AddHours(2));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync();

        var req = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = $"REQ-APIEXP-{Guid.NewGuid():N}"[..18],
            RequestType = RequestType.Out,
            Status = RequestStatus.ReadyForGate,
            RequestedBy = user.Id,
            RequestedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        var item = new RequestItem
        {
            Id = Guid.NewGuid(),
            RequestId = req.Id,
            MaterialId = mat.Id,
            RequestedQuantity = 20m,
            ActualQuantity = 20m,
            CreatedAt = now
        };
        req.RequestItems.Add(item);
        db.MaterialRequests.Add(req);

        var alloc = new RequestItemBatchAllocation
        {
            Id = Guid.NewGuid(),
            RequestItemId = item.Id,
            BatchId = b.Id,
            StockId = s.Id,
            Quantity = 20m,
            Status = "ACTIVE",
            AllocatedAt = now,
            CreatedAt = now
        };
        db.RequestItemBatchAllocations.Add(alloc);
        s.ReservedQuantity = 20m;
        await db.SaveChangesAsync();

        var bInDb = await db.MaterialBatches.FindAsync(b.Id);
        bInDb!.Status = "EXPIRED";
        await db.SaveChangesAsync();

        var gateClient = await AuthClientAsync(GateUser, GatePass);
        var resp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            ScanMethod = "MANUAL",
            Items = new List<ConfirmGateItemDto>
            {
                new() { RequestItemId = item.Id, ConfirmedQuantity = 20m }
            }
        }));

        resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var body = await resp.Content.ReadAsStringAsync();
        body.Should().Contain("GATE_OUT_BLOCKED");
    }

    // ── Helper methods ──
    private async Task<(Guid SuppId, Guid VehId, Guid DrvId, Guid MatId)> GetMasterIdsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var s = await db.Suppliers.FirstAsync(x => x.IsActive);
        var v = await db.Vehicles.FirstAsync(x => x.IsActive);
        var d = await db.Drivers.FirstAsync(x => x.IsActive);
        var m = await db.Materials.FirstAsync(x => x.IsActive);
        return (s.Id, v.Id, d.Id, m.Id);
    }

    private async Task<T?> ParseAsync<T>(HttpResponseMessage resp)
    {
        var json = await resp.Content.ReadAsStringAsync();
        var res = JsonSerializer.Deserialize<ApiResponse<T>>(json, _jsonOpts);
        return res != null ? res.Data : default;
    }
}

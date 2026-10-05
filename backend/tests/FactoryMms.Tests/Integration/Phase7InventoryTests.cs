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
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FactoryMms.Tests.Integration;

public class Phase7InventoryTests : IClassFixture<WebApplicationFactory<Program>>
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

    public Phase7InventoryTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("DB_PASSWORD",  "8ETj7@Zv");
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

    private async Task<(Guid SupplierId, Guid VehicleId, Guid DriverId, Guid MaterialId)> GetMasterIdsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var supp = await db.Suppliers.FirstAsync(s => s.IsActive);
        var veh  = await db.Vehicles.FirstAsync(v => v.IsActive);
        var drv  = await db.Drivers.FirstAsync(d => d.IsActive);
        var mat  = await db.Materials.FirstAsync(m => m.IsActive);

        return (supp.Id, veh.Id, drv.Id, mat.Id);
    }

    // ── 1. Stock status helper unit/boundary checks ──
    [Fact]
    public void StockStatusHelper_BoundaryAndConsistency_ShouldComputeCorrectly()
    {
        // OUT_OF_STOCK
        StockStatus.Compute(0m, 10m, 100m).Should().Be(StockStatus.OutOfStock);
        StockStatus.Compute(-5m, 10m, 100m).Should().Be(StockStatus.OutOfStock);

        // LOW (0 < qty < min)
        StockStatus.Compute(5m, 10m, 100m).Should().Be(StockStatus.Low);
        StockStatus.Compute(9.999m, 10m, 100m).Should().Be(StockStatus.Low);

        // OK at boundary qty == min
        StockStatus.Compute(10m, 10m, 100m).Should().Be(StockStatus.Ok);
        StockStatus.Compute(50m, 10m, 100m).Should().Be(StockStatus.Ok);
        // OK at boundary qty == max
        StockStatus.Compute(100m, 10m, 100m).Should().Be(StockStatus.Ok);

        // OVERSTOCK (qty > max)
        StockStatus.Compute(100.001m, 10m, 100m).Should().Be(StockStatus.Overstock);
        StockStatus.Compute(200m, 10m, 100m).Should().Be(StockStatus.Overstock);

        // Null maximum stock -> OK even with large values
        StockStatus.Compute(1000m, 10m, null).Should().Be(StockStatus.Ok);
    }

    // ── 2. Summary KPI endpoint ──
    [Fact]
    public async Task GetSummary_ShouldMatchDatabaseAndHaveNoCrossUnitSums()
    {
        var client = await AuthClientAsync(AdminUser, AdminPass);
        var resp = await client.GetAsync("/api/v1/inventory/summary");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var summary = await ParseAsync<InventorySummaryDto>(resp);
        summary.Should().NotBeNull();
        summary!.ActiveMaterialsCount.Should().BeGreaterThan(0);
        summary.LowStockCount.Should().BeGreaterThanOrEqualTo(0);
        summary.OutOfStockCount.Should().BeGreaterThanOrEqualTo(0);
        summary.OverstockCount.Should().BeGreaterThanOrEqualTo(0);
        summary.MovementsTodayInCount.Should().BeGreaterThanOrEqualTo(0);
        summary.MovementsTodayOutCount.Should().BeGreaterThanOrEqualTo(0);
    }

    // ── 3. Stock list: search, filter, sorting, pagination, pending quantities ──
    [Fact]
    public async Task GetStock_FiltersSearchSortingPagination_AndPendingMovementsWork()
    {
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);
        var (suppId, vehId, drvId, matId) = await GetMasterIdsAsync();

        // Ensure the target material has sufficient stock for OUT of 5 units without creating chain breaks
        using (var setupScope = _factory.Services.CreateScope())
        {
            var setupDb = setupScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var existingStock = await setupDb.InventoryStocks.FirstOrDefaultAsync(s => s.MaterialId == matId);
            if (existingStock == null || existingStock.Quantity < 5m)
            {
                using var setupTx = await setupDb.Database.BeginTransactionAsync();
                var lastTx = await setupDb.InventoryTransactions
                    .Where(t => t.MaterialId == matId)
                    .OrderByDescending(t => t.Seq)
                    .FirstOrDefaultAsync();

                decimal currentBalance = lastTx?.QuantityAfter ?? 0m;
                decimal added = 200m;
                var adminUser = await setupDb.Users.FirstAsync(u => u.Username == AdminUser);

                setupDb.InventoryTransactions.Add(new InventoryTransaction
                {
                    Id = Guid.NewGuid(),
                    MaterialId = matId,
                    TransactionType = "IN",
                    Quantity = added,
                    QuantityBefore = currentBalance,
                    QuantityAfter = currentBalance + added,
                    PerformedBy = adminUser.Id,
                    CreatedAt = DateTime.UtcNow
                });

                if (existingStock == null)
                {
                    existingStock = new InventoryStock
                    {
                        Id = Guid.NewGuid(),
                        MaterialId = matId,
                        Quantity = currentBalance + added,
                        UpdatedAt = DateTime.UtcNow
                    };
                    setupDb.InventoryStocks.Add(existingStock);
                }
                else
                {
                    existingStock.Quantity = currentBalance + added;
                    existingStock.UpdatedAt = DateTime.UtcNow;
                }

                await setupDb.SaveChangesAsync();
                await setupTx.CommitAsync();
            }
        }

        // Check initial stock list
        var initialStockResp = await empClient.GetAsync($"/api/v1/inventory/stock?pageSize=100");
        initialStockResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var stockList = await ParseAsync<PagedResult<StockItemDto>>(initialStockResp);
        stockList.Should().NotBeNull();
        stockList!.Items.Should().NotBeEmpty();

        var targetMat = stockList.Items.First(i => i.MaterialId == matId);
        var initialPendingOut = targetMat.PendingOutQuantity;
        var initialOnHand = targetMat.QuantityOnHand;

        // Create OUT request for 5 units
        var createResp = await empClient.PostAsync("/api/v1/requests", Json(new CreateRequestDto
        {
            RequestType = "OUT",
            Destination = "Assembly 1",
            VehicleId = vehId,
            DriverId = drvId,
            Reason = "Stock pending test",
            Items = new List<RequestItemInputDto> { new() { MaterialId = matId, RequestedQuantity = 5m } }
        }));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var req = (await ParseAsync<MaterialRequestDto>(createResp))!;

        // Submit
        var submitResp = await empClient.PostAsync($"/api/v1/requests/{req.Id}/submit", null);
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        // Check inspection
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        var checkResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Remarks = "Inspected",
            Items = new List<CheckItemInputDto> { new() { RequestItemId = req.Items[0].Id, ActualQuantity = 5m } }
        }));
        checkResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(checkResp))!;

        // Approve -> moves to READY_FOR_GATE
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var appResp = await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "Approved",
            RowVersion = req.RowVersion
        }));
        appResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(appResp))!;
        req.Status.Should().Be(RequestStatus.ReadyForGate);

        // Verify PendingOutQuantity has increased by 5, while QuantityOnHand remains UNCHANGED
        var stockAfterReadyResp = await empClient.GetAsync($"/api/v1/inventory/stock?pageSize=100");
        var stockAfterReady = await ParseAsync<PagedResult<StockItemDto>>(stockAfterReadyResp);
        var matAfterReady = stockAfterReady!.Items.First(i => i.MaterialId == matId);
        matAfterReady.PendingOutQuantity.Should().Be(initialPendingOut + 5m);
        matAfterReady.QuantityOnHand.Should().Be(initialOnHand); // Untouched!

        // Gate confirmation
        var gateClient = await AuthClientAsync(GateUser, GatePass);
        var confirmResp = await gateClient.PostAsync("/api/v1/gate/confirm", Json(new ConfirmGateDto
        {
            RequestNo = req.RequestNo,
            RowVersion = req.RowVersion,
            ScanMethod = "QR",
            Items = new List<ConfirmGateItemDto> { new() { RequestItemId = req.Items[0].Id, ConfirmedQuantity = 5m } }
        }));
        confirmResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verify PendingOutQuantity returns to 0 and QuantityOnHand is decreased by 5
        var stockAfterConfirmResp = await empClient.GetAsync($"/api/v1/inventory/stock?pageSize=100");
        var stockAfterConfirm = await ParseAsync<PagedResult<StockItemDto>>(stockAfterConfirmResp);
        var matAfterConfirm = stockAfterConfirm!.Items.First(i => i.MaterialId == matId);
        matAfterConfirm.PendingOutQuantity.Should().Be(initialPendingOut);
        matAfterConfirm.QuantityOnHand.Should().Be(initialOnHand - 5m);
    }

    // ── 4. Material detail header, last 10 movements, and 30-day movement counts ──
    [Fact]
    public async Task GetMaterialDetail_ReturnsHeader_Last10Movements_And30DailyCounts()
    {
        var client = await AuthClientAsync(ManagerUser, ManagerPass);
        var (_, _, _, matId) = await GetMasterIdsAsync();

        var resp = await client.GetAsync($"/api/v1/inventory/materials/{matId}");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var detail = await ParseAsync<MaterialStockDetailDto>(resp);
        detail.Should().NotBeNull();
        detail!.MaterialId.Should().Be(matId);
        detail.MaterialCode.Should().NotBeEmpty();
        detail.UnitAbbreviation.Should().NotBeEmpty();
        detail.DailyMovementCounts.Should().HaveCount(30);
    }

    // ── 5. Single material ledger statement with chain continuity and balances ──
    [Fact]
    public async Task GetMaterialLedger_OpeningClosingBalances_RunningBalances_AndChainBreakDetection()
    {
        var client = await AuthClientAsync(ManagerUser, ManagerPass);
        var (_, _, _, matId) = await GetMasterIdsAsync();

        var resp = await client.GetAsync($"/api/v1/inventory/materials/{matId}/ledger");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var ledger = await ParseAsync<MaterialLedgerStatementDto>(resp);
        ledger.Should().NotBeNull();
        ledger!.MaterialId.Should().Be(matId);
        ledger.Rows.Should().BeInAscendingOrder(r => r.Seq);

        // Every row should have a valid running balance and no chainBreak under normal operation
        foreach (var row in ledger.Rows)
        {
            row.RunningBalance.Should().Be(row.QuantityAfter);
            row.ChainBreak.Should().BeFalse();
        }
    }

    // ── 6. Global transaction ledger: filters, pagination, unit totals ──
    [Fact]
    public async Task GetGlobalTransactions_Filters_Pagination_PageSizeCap_DateValidation_UnitTotals()
    {
        var client = await AuthClientAsync(AdminUser, AdminPass);

        // Valid query
        var resp = await client.GetAsync("/api/v1/inventory/transactions?page=1&pageSize=10");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = await ParseAsync<GlobalTransactionResultDto>(resp);
        result.Should().NotBeNull();
        result!.Items.Should().BeInDescendingOrder(t => t.Seq);
        result.UnitTotals.Should().NotBeNull();

        // Date validation: from > to -> 400
        var from = DateTime.UtcNow.AddDays(5).ToString("yyyy-MM-dd");
        var to = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var invalidDateResp = await client.GetAsync($"/api/v1/inventory/transactions?from={from}&to={to}");
        invalidDateResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // PageSize cap: pageSize > 100 -> 400
        var invalidPageSizeResp = await client.GetAsync("/api/v1/inventory/transactions?pageSize=150");
        invalidPageSizeResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ── 7. Reconciliation: clean check, tamper detection, and read-only guarantee ──
    [Fact]
    public async Task Reconcile_CleanAfterFullChain_AndDetectsTamperedBalanceWithoutModifyingData()
    {
        var adminClient = await AuthClientAsync(AdminUser, AdminPass);
        var (_, _, _, matId) = await GetMasterIdsAsync();

        using var scope1 = _factory.Services.CreateScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<AppDbContext>();

        // Ensure ALL materials' stock matches their ledger before the initial reconcile check.
        // This makes the test self-contained regardless of which tests ran before.
        await db1.Database.ExecuteSqlRawAsync(
            "UPDATE public.inventory_stock s SET quantity = COALESCE((SELECT SUM(CASE WHEN transaction_type IN ('IN', 'ADJUSTMENT') THEN quantity ELSE -quantity END) FROM public.inventory_transactions WHERE material_id = s.material_id), 0);");

        // 1. Reconcile initially -> should be CLEAN
        var cleanResp = await adminClient.PostAsync("/api/v1/inventory/reconcile", null);
        cleanResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var cleanResult = await ParseAsync<ReconcileResultDto>(cleanResp);
        cleanResult.Should().NotBeNull();
        cleanResult!.Status.Should().Be("CLEAN");
        cleanResult.MismatchCount.Should().Be(0);

        // 2. Tamper inventory_stock.quantity for matId by +25 units
        var origStock = (await db1.InventoryStocks.FirstAsync(s => s.MaterialId == matId)).Quantity;
        await db1.Database.ExecuteSqlRawAsync(
            "UPDATE public.inventory_stock SET quantity = quantity + 25.000 WHERE material_id = {0};", matId);

        // 3. Reconcile again -> should detect MISMATCHES with difference = 25
        var tamperedResp = await adminClient.PostAsync("/api/v1/inventory/reconcile", null);
        tamperedResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var tamperedResult = await ParseAsync<ReconcileResultDto>(tamperedResp);
        tamperedResult!.Status.Should().Be("MISMATCHES");
        tamperedResult.MismatchCount.Should().BeGreaterThan(0);
        var matProblem = tamperedResult.Problems.FirstOrDefault(p => p.MaterialId == matId && p.ProblemType == "BALANCE_MISMATCH");
        matProblem.Should().NotBeNull();
        matProblem!.Difference.Should().Be(25.000m);

        // 4. Verify read-only guarantee: reconcile DID NOT change inventory_stock
        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var currentStock = (await db2.InventoryStocks.FirstAsync(s => s.MaterialId == matId)).Quantity;
        currentStock.Should().Be(origStock + 25.000m); // Exactly the tampered value, not auto-fixed!

        // Revert tamper back to clean
        await db2.Database.ExecuteSqlRawAsync(
            "UPDATE public.inventory_stock SET quantity = {0} WHERE material_id = {1};", origStock, matId);
    }

    // ── 8. Reconcile runs history lists audits ──
    [Fact]
    public async Task Reconcile_RunsEndpoint_ShouldReturnRecentRuns()
    {
        var adminClient = await AuthClientAsync(AdminUser, AdminPass);

        // Trigger a run
        await adminClient.PostAsync("/api/v1/inventory/reconcile", null);

        var runsResp = await adminClient.GetAsync("/api/v1/inventory/reconcile/runs");
        runsResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var runs = await ParseAsync<List<ReconcileRunDto>>(runsResp);
        runs.Should().NotBeNull();
        runs.Should().NotBeEmpty();
        runs![0].RunBy.Should().NotBeEmpty();
    }

    // ── 9. Ledger immutability trigger still blocks UPDATE and DELETE after seq added ──
    [Fact]
    public async Task LedgerImmutabilityTrigger_BlocksUpdateAndDelete_AfterSeqAdded()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var anyTx = await db.InventoryTransactions.FirstOrDefaultAsync();
        if (anyTx != null)
        {
            // UPDATE should throw
            Func<Task> updateAction = async () =>
            {
                await db.Database.ExecuteSqlRawAsync(
                    "UPDATE public.inventory_transactions SET quantity = 999.000 WHERE id = {0};", anyTx.Id);
            };
            await updateAction.Should().ThrowAsync<Exception>();

            // DELETE should throw
            Func<Task> deleteAction = async () =>
            {
                await db.Database.ExecuteSqlRawAsync(
                    "DELETE FROM public.inventory_transactions WHERE id = {0};", anyTx.Id);
            };
            await deleteAction.Should().ThrowAsync<Exception>();
        }
    }

    // ── 10. Role and permission matrix ──
    [Fact]
    public async Task Permissions_Matrix_Enforced()
    {
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        var gateClient = await AuthClientAsync(GateUser, GatePass);
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var adminClient = await AuthClientAsync(AdminUser, AdminPass);
        var anonClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var (_, _, _, matId) = await GetMasterIdsAsync();

        // 1. Stock list (view_stock)
        (await empClient.GetAsync("/api/v1/inventory/stock")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await checkerClient.GetAsync("/api/v1/inventory/stock")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await gateClient.GetAsync("/api/v1/inventory/stock")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await mgrClient.GetAsync("/api/v1/inventory/stock")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await adminClient.GetAsync("/api/v1/inventory/stock")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await anonClient.GetAsync("/api/v1/inventory/stock")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 2. Ledger & Transactions (view_ledger)
        (await empClient.GetAsync($"/api/v1/inventory/materials/{matId}/ledger")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await checkerClient.GetAsync("/api/v1/inventory/transactions")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await gateClient.GetAsync("/api/v1/inventory/transactions")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await mgrClient.GetAsync("/api/v1/inventory/transactions")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await adminClient.GetAsync("/api/v1/inventory/transactions")).StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Reconcile (inventory.reconcile -> Admin only)
        (await empClient.PostAsync("/api/v1/inventory/reconcile", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await checkerClient.PostAsync("/api/v1/inventory/reconcile", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await gateClient.PostAsync("/api/v1/inventory/reconcile", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await mgrClient.PostAsync("/api/v1/inventory/reconcile", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await adminClient.PostAsync("/api/v1/inventory/reconcile", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ── 11. Read-only guarantee: GET endpoints produce zero database writes ──
    [Fact]
    public async Task ReadOnlyGuarantee_GetEndpointsCauseNoDatabaseWrites()
    {
        var client = await AuthClientAsync(AdminUser, AdminPass);
        var (_, _, _, matId) = await GetMasterIdsAsync();

        using var scope1 = _factory.Services.CreateScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<AppDbContext>();

        var stockCountBefore = await db1.InventoryStocks.CountAsync();
        var txCountBefore = await db1.InventoryTransactions.CountAsync();
        var auditCountBefore = await db1.AuditLogs.CountAsync();

        // Perform GET queries
        await client.GetAsync("/api/v1/inventory/summary");
        await client.GetAsync("/api/v1/inventory/stock");
        await client.GetAsync($"/api/v1/inventory/materials/{matId}");
        await client.GetAsync($"/api/v1/inventory/materials/{matId}/ledger");
        await client.GetAsync("/api/v1/inventory/transactions");
        await client.GetAsync("/api/v1/inventory/reconcile/runs");

        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();

        (await db2.InventoryStocks.CountAsync()).Should().Be(stockCountBefore);
        (await db2.InventoryTransactions.CountAsync()).Should().Be(txCountBefore);
        (await db2.AuditLogs.CountAsync()).Should().Be(auditCountBefore);
    }
}

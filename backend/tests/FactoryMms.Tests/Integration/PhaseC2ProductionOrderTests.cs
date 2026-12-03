using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Auth;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.ProductionOrders;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FactoryMms.Tests.Integration;

public class PhaseC2ProductionOrderTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly JsonSerializerOptions _jsonOpts;

    private const string AdminUser = "Admin";
    private const string AdminPass = "5121472";
    private const string ProductionUser = "production";
    private const string ProductionPass = "Production123!";
    private const string ManagerUser = "manager";
    private const string ManagerPass = "Manager123!";
    private const string EmployeeUser = "employee";
    private const string EmployeePass = "Employee123!";

    public PhaseC2ProductionOrderTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", "super_secret_jwt_key_factory_material_tracking_system_2026_secure!");
        Environment.SetEnvironmentVariable("SWAGGER_ENABLED", "true");

        _factory = factory;
        _jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    }

    public async Task InitializeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Reconcile any orphan stock rows without transactions in test database
        await db.Database.ExecuteSqlRawAsync(@"
            INSERT INTO inventory_transactions (id, material_id, batch_id, location_id, transaction_type, quantity, quantity_before, quantity_after, performed_by, created_at)
            SELECT gen_random_uuid(), s.material_id, s.batch_id, s.location_id, 'IN', s.quantity, 0, s.quantity, (SELECT id FROM users LIMIT 1), NOW()
            FROM inventory_stock s
            LEFT JOIN (
                SELECT material_id, batch_id, SUM(CASE WHEN transaction_type = 'IN' THEN quantity WHEN transaction_type IN ('OUT', 'WASTAGE') THEN -quantity WHEN transaction_type = 'ADJUSTMENT' THEN (quantity_after - quantity_before) ELSE 0 END) as ledger_qty
                FROM inventory_transactions
                GROUP BY material_id, batch_id
            ) l ON s.material_id = l.material_id AND s.batch_id = l.batch_id
            WHERE COALESCE(l.ledger_qty, 0) < s.quantity;
        ");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private StringContent Json(object obj) =>
        new(JsonSerializer.Serialize(obj), Encoding.UTF8, "application/json");

    private async Task<string> GetTokenAsync(string username, string password)
    {
        var client = _factory.CreateClient();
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
        var client = _factory.CreateClient();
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

    private async Task<(Recipe recipe, Material ingredient, Material product, StorageLocation location)> SeedActiveRecipeWithIngredientsAsync(AppDbContext db)
    {
        var unitKg = await db.Units.FirstOrDefaultAsync(u => u.Abbreviation == "kg")
            ?? await db.Units.FirstAsync();

        var unitPcs = await db.Units.FirstOrDefaultAsync(u => u.Abbreviation == "pcs")
            ?? await db.Units.FirstAsync();

        var cat = await db.MaterialCategories.FirstAsync();
        var location = await db.StorageLocations.FirstOrDefaultAsync(l => l.IsActive)
            ?? new StorageLocation
            {
                Id = Guid.NewGuid(),
                Code = $"LOC-TEST-{Guid.NewGuid():N}"[..15],
                Name = "Test Location",
                StorageType = "DRY",
                IsActive = true
            };
        if (!await db.StorageLocations.AnyAsync(l => l.Id == location.Id))
        {
            db.StorageLocations.Add(location);
            await db.SaveChangesAsync();
        }

        var product = new Material
        {
            Id = Guid.NewGuid(),
            MaterialCode = $"FG-{Guid.NewGuid():N}"[..12],
            Name = "Test Baked Cake " + Guid.NewGuid().ToString("N")[..6],
            MaterialType = "FINISHED_GOOD",
            CategoryId = cat.Id,
            UnitId = unitPcs.Id,
            IsPerishable = false,
            IsActive = true
        };
        db.Materials.Add(product);

        var ingredient = new Material
        {
            Id = Guid.NewGuid(),
            MaterialCode = $"RM-{Guid.NewGuid():N}"[..12],
            Name = "Test Baking Flour " + Guid.NewGuid().ToString("N")[..6],
            MaterialType = "RAW_MATERIAL",
            CategoryId = cat.Id,
            UnitId = unitKg.Id,
            IsPerishable = true,
            IsActive = true
        };
        db.Materials.Add(ingredient);
        await db.SaveChangesAsync();

        var recipe = new Recipe
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            Name = "Cake Recipe V1 " + Guid.NewGuid().ToString("N")[..6],
            OutputQuantity = 10m, // Produces 10 cakes
            OutputUnitId = unitPcs.Id,
            ExpectedYield = 100m,
            Version = 1,
            Status = "ACTIVE",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        recipe.Lines.Add(new RecipeLine
        {
            Id = Guid.NewGuid(),
            RecipeId = recipe.Id,
            MaterialId = ingredient.Id,
            Quantity = 5m, // Requires 5kg flour per 10 cakes
            UnitId = unitKg.Id,
            AllowedWastagePercentage = 0m
        });
        db.Recipes.Add(recipe);
        await db.SaveChangesAsync();

        return (recipe, ingredient, product, location);
    }

    private static async Task<(MaterialBatch batch, InventoryStock stock)> CreateBatchWithStockAsync(
        AppDbContext db,
        Guid materialId,
        Guid locationId,
        decimal quantity,
        DateTime? expiryDate = null,
        string status = "AVAILABLE",
        decimal reservedQuantity = 0m)
    {
        var batch = new MaterialBatch
        {
            Id = Guid.NewGuid(),
            MaterialId = materialId,
            BatchNo = $"BATCH-{Guid.NewGuid():N}"[..18],
            Status = status,
            ExpiryDate = expiryDate,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.MaterialBatches.Add(batch);

        var stock = new InventoryStock
        {
            Id = Guid.NewGuid(),
            MaterialId = materialId,
            BatchId = batch.Id,
            LocationId = locationId,
            Quantity = quantity,
            ReservedQuantity = reservedQuantity,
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
                    (gen_random_uuid(), {0}, {1}, {2}, 'IN', {3}, 0, {3}, {4}, NOW())
            ", materialId, batch.Id, locationId, quantity, adminUser.Id);
        }

        return (batch, stock);
    }

    [Fact]
    public async Task C2_01_Production_Creates_Order_In_Draft_Status()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (recipe, _, _, _) = await SeedActiveRecipeWithIngredientsAsync(db);

        var prodClient = await AuthClientAsync(ProductionUser, ProductionPass);

        var createDto = new CreateProductionOrderDto
        {
            RecipeId = recipe.Id,
            PlannedOutputQuantity = 20m,
            PlannedDate = DateTime.UtcNow.AddDays(1),
            Remarks = "Production batch for celebration"
        };

        var resp = await prodClient.PostAsync("/api/v1/production-orders", Json(createDto));
        resp.StatusCode.Should().Be(HttpStatusCode.Created);

        var order = await ParseAsync<ProductionOrderDto>(resp);
        order.Should().NotBeNull();
        order!.Id.Should().NotBeEmpty();
        order.OrderNumber.Should().StartWith("PO-");
        order.RecipeId.Should().Be(recipe.Id);
        order.RecipeVersion.Should().Be(recipe.Version);
        order.PlannedOutputQuantity.Should().Be(20m);
        order.Status.Should().Be("DRAFT");
        order.StatusHistories.Should().NotBeEmpty();
        order.StatusHistories[0].ToStatus.Should().Be("DRAFT");

        // Verify Admin and Manager cannot create orders (Production only)
        var adminClient = await AuthClientAsync(AdminUser, AdminPass);
        var adminResp = await adminClient.PostAsync("/api/v1/production-orders", Json(createDto));
        adminResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var mgrResp = await mgrClient.PostAsync("/api/v1/production-orders", Json(createDto));
        mgrResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task C2_02_Production_Submits_Draft_Order_To_PendingApproval()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (recipe, _, _, _) = await SeedActiveRecipeWithIngredientsAsync(db);

        var prodClient = await AuthClientAsync(ProductionUser, ProductionPass);
        var createResp = await prodClient.PostAsync("/api/v1/production-orders", Json(new CreateProductionOrderDto
        {
            RecipeId = recipe.Id,
            PlannedOutputQuantity = 10m,
            PlannedDate = DateTime.UtcNow.AddDays(2),
            Remarks = "To submit"
        }));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await ParseAsync<ProductionOrderDto>(createResp))!;

        // Submit order
        var submitResp = await prodClient.PostAsync($"/api/v1/production-orders/{created.Id}/submit",
            Json(new TransitionOrderDto { Remarks = "Ready for review" }));
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var submitted = (await ParseAsync<ProductionOrderDto>(submitResp))!;
        submitted.Status.Should().Be("PENDING_APPROVAL");
        submitted.StatusHistories.Should().Contain(h => h.FromStatus == "DRAFT" && h.ToStatus == "PENDING_APPROVAL");
    }

    [Fact]
    public async Task C2_03_Creator_Cannot_Approve_Own_Order_ServerSide_Segregation()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (recipe, _, _, _) = await SeedActiveRecipeWithIngredientsAsync(db);

        // Production creates and submits
        var prodClient = await AuthClientAsync(ProductionUser, ProductionPass);
        var createResp = await prodClient.PostAsync("/api/v1/production-orders", Json(new CreateProductionOrderDto
        {
            RecipeId = recipe.Id,
            PlannedOutputQuantity = 10m,
            PlannedDate = DateTime.UtcNow.AddDays(1)
        }));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await ParseAsync<ProductionOrderDto>(createResp))!;

        await prodClient.PostAsync($"/api/v1/production-orders/{created.Id}/submit", Json(new TransitionOrderDto()));

        // Production user cannot call /approve (403 Forbidden)
        var approveByProdResp = await prodClient.PostAsync($"/api/v1/production-orders/{created.Id}/approve", Json(new TransitionOrderDto()));
        approveByProdResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Even directly via service: creator cannot approve
        var orderService = scope.ServiceProvider.GetRequiredService<IProductionOrderService>();
        Func<Task> approveAction = async () => await orderService.ApproveAsync(created.Id, created.CreatedById);
        await approveAction.Should().ThrowAsync<Exception>()
            .WithMessage("*Creator and approver must be different users*");
    }

    [Fact]
    public async Task C2_04_Manager_Approve_Allocates_Batches_FEFO_And_Reserves_Stock()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (recipe, ingredient, _, location) = await SeedActiveRecipeWithIngredientsAsync(db);

        // Seed two batches of ingredient using CreateBatchWithStockAsync:
        // Batch 1: Expiry in 5 days, Qty 10
        // Batch 2: Expiry in 20 days, Qty 10
        var (batch1, stock1) = await CreateBatchWithStockAsync(db, ingredient.Id, location.Id, 10m, DateTime.UtcNow.AddDays(5));
        var (batch2, stock2) = await CreateBatchWithStockAsync(db, ingredient.Id, location.Id, 10m, DateTime.UtcNow.AddDays(20));

        // Recipe: 10 output requires 5kg flour.
        // Planned: 30 output requires 15kg flour.
        // FEFO should allocate: 10kg from Batch 1 (expires in 5 days), 5kg from Batch 2 (expires in 20 days)
        var prodClient = await AuthClientAsync(ProductionUser, ProductionPass);
        var createResp = await prodClient.PostAsync("/api/v1/production-orders", Json(new CreateProductionOrderDto
        {
            RecipeId = recipe.Id,
            PlannedOutputQuantity = 30m,
            PlannedDate = DateTime.UtcNow.AddDays(3),
            Remarks = "FEFO allocation test"
        }));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await ParseAsync<ProductionOrderDto>(createResp))!;

        var submitResp = await prodClient.PostAsync($"/api/v1/production-orders/{created.Id}/submit", Json(new TransitionOrderDto()));
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Manager approves
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var approveResp = await mgrClient.PostAsync($"/api/v1/production-orders/{created.Id}/approve",
            Json(new TransitionOrderDto { Remarks = "Approved with FEFO reservations" }));
        approveResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var approved = (await ParseAsync<ProductionOrderDto>(approveResp))!;
        approved.Status.Should().Be("APPROVED");
        approved.ApprovedById.Should().NotBeNull();
        approved.ApprovedAt.Should().NotBeNull();
        approved.Allocations.Should().HaveCount(2);

        // Verify FEFO order: batch1 first with 10kg, then batch2 with 5kg
        var alloc1 = approved.Allocations.First(a => a.BatchId == batch1.Id);
        alloc1.Quantity.Should().Be(10m);
        alloc1.Status.Should().Be("ACTIVE");

        var alloc2 = approved.Allocations.First(a => a.BatchId == batch2.Id);
        alloc2.Quantity.Should().Be(5m);
        alloc2.Status.Should().Be("ACTIVE");

        // Verify stock reserved_quantity in database
        using var checkScope = _factory.Services.CreateScope();
        var checkDb = checkScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var updatedStock1 = await checkDb.InventoryStocks.FindAsync(stock1.Id);
        var updatedStock2 = await checkDb.InventoryStocks.FindAsync(stock2.Id);

        updatedStock1!.ReservedQuantity.Should().Be(10m);
        updatedStock2!.ReservedQuantity.Should().Be(5m);
    }

    [Fact]
    public async Task C2_05_Approve_Fails_With_409_Conflict_When_Insufficient_Stock()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (recipe, ingredient, _, location) = await SeedActiveRecipeWithIngredientsAsync(db);

        // Seed only 2kg of ingredient
        var (_, stock) = await CreateBatchWithStockAsync(db, ingredient.Id, location.Id, 2m, DateTime.UtcNow.AddDays(30));

        // Planned output 20 requires 10kg (short by 8kg)
        var prodClient = await AuthClientAsync(ProductionUser, ProductionPass);
        var createResp = await prodClient.PostAsync("/api/v1/production-orders", Json(new CreateProductionOrderDto
        {
            RecipeId = recipe.Id,
            PlannedOutputQuantity = 20m,
            PlannedDate = DateTime.UtcNow.AddDays(2)
        }));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await ParseAsync<ProductionOrderDto>(createResp))!;

        await prodClient.PostAsync($"/api/v1/production-orders/{created.Id}/submit", Json(new TransitionOrderDto()));

        // Manager approves -> 409 Conflict
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var approveResp = await mgrClient.PostAsync($"/api/v1/production-orders/{created.Id}/approve", Json(new TransitionOrderDto()));
        approveResp.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var errBody = await approveResp.Content.ReadAsStringAsync();
        errBody.Should().Contain("INSUFFICIENT_STOCK");

        // Verify order remained PENDING_APPROVAL and nothing was reserved
        using var checkScope = _factory.Services.CreateScope();
        var checkDb = checkScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var orderAfter = await checkDb.ProductionOrders
            .Include(o => o.Allocations)
            .FirstOrDefaultAsync(o => o.Id == created.Id);

        orderAfter!.Status.Should().Be("PENDING_APPROVAL");
        orderAfter.Allocations.Should().BeEmpty();

        var stockAfter = await checkDb.InventoryStocks.FindAsync(stock.Id);
        stockAfter!.ReservedQuantity.Should().Be(0m);
    }

    [Fact]
    public async Task C2_06_Expired_And_Quarantined_Batches_Are_Never_Allocated()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (recipe, ingredient, _, location) = await SeedActiveRecipeWithIngredientsAsync(db);

        // 1. Expired batch with 100kg
        await CreateBatchWithStockAsync(db, ingredient.Id, location.Id, 100m, DateTime.UtcNow.AddDays(-2), "AVAILABLE");
        // 2. Quarantined batch with 100kg
        await CreateBatchWithStockAsync(db, ingredient.Id, location.Id, 100m, DateTime.UtcNow.AddDays(40), "QUARANTINED");

        // Needs 5kg. If expired/quarantined were used it would pass, but since they are ignored it must fail with 409
        var prodClient = await AuthClientAsync(ProductionUser, ProductionPass);
        var createResp = await prodClient.PostAsync("/api/v1/production-orders", Json(new CreateProductionOrderDto
        {
            RecipeId = recipe.Id,
            PlannedOutputQuantity = 10m,
            PlannedDate = DateTime.UtcNow.AddDays(1)
        }));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await ParseAsync<ProductionOrderDto>(createResp))!;

        await prodClient.PostAsync($"/api/v1/production-orders/{created.Id}/submit", Json(new TransitionOrderDto()));

        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var approveResp = await mgrClient.PostAsync($"/api/v1/production-orders/{created.Id}/approve", Json(new TransitionOrderDto()));
        approveResp.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var errBody = await approveResp.Content.ReadAsStringAsync();
        errBody.Should().Contain("INSUFFICIENT_STOCK");
    }

    [Fact]
    public async Task C2_07_Production_Starts_Approved_Order_Moves_To_InProduction()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (recipe, ingredient, _, location) = await SeedActiveRecipeWithIngredientsAsync(db);

        // Seed enough stock
        await CreateBatchWithStockAsync(db, ingredient.Id, location.Id, 20m, DateTime.UtcNow.AddDays(30));

        var prodClient = await AuthClientAsync(ProductionUser, ProductionPass);
        var createResp = await prodClient.PostAsync("/api/v1/production-orders", Json(new CreateProductionOrderDto
        {
            RecipeId = recipe.Id,
            PlannedOutputQuantity = 10m,
            PlannedDate = DateTime.UtcNow.AddDays(1)
        }));
        var created = (await ParseAsync<ProductionOrderDto>(createResp))!;

        // Cannot start from DRAFT
        var startDraftResp = await prodClient.PostAsync($"/api/v1/production-orders/{created.Id}/start", Json(new TransitionOrderDto()));
        startDraftResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        await prodClient.PostAsync($"/api/v1/production-orders/{created.Id}/submit", Json(new TransitionOrderDto()));

        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        await mgrClient.PostAsync($"/api/v1/production-orders/{created.Id}/approve", Json(new TransitionOrderDto()));

        // Production starts order
        var startResp = await prodClient.PostAsync($"/api/v1/production-orders/{created.Id}/start",
            Json(new TransitionOrderDto { Remarks = "Starting baking process" }));
        startResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var started = (await ParseAsync<ProductionOrderDto>(startResp))!;
        started.Status.Should().Be("IN_PRODUCTION");
        started.StartedById.Should().NotBeNull();
        started.StartedAt.Should().NotBeNull();
        started.StatusHistories.Should().Contain(h => h.FromStatus == "APPROVED" && h.ToStatus == "IN_PRODUCTION");
    }

    [Fact]
    public async Task C2_08_Manager_Reject_After_Approval_Releases_Reservations()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (recipe, ingredient, _, location) = await SeedActiveRecipeWithIngredientsAsync(db);

        var (_, stock) = await CreateBatchWithStockAsync(db, ingredient.Id, location.Id, 25m, DateTime.UtcNow.AddDays(30));

        var prodClient = await AuthClientAsync(ProductionUser, ProductionPass);
        var createResp = await prodClient.PostAsync("/api/v1/production-orders", Json(new CreateProductionOrderDto
        {
            RecipeId = recipe.Id,
            PlannedOutputQuantity = 10m,
            PlannedDate = DateTime.UtcNow.AddDays(1)
        }));
        var created = (await ParseAsync<ProductionOrderDto>(createResp))!;
        await prodClient.PostAsync($"/api/v1/production-orders/{created.Id}/submit", Json(new TransitionOrderDto()));

        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var appResp = await mgrClient.PostAsync($"/api/v1/production-orders/{created.Id}/approve", Json(new TransitionOrderDto()));
        appResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verify stock is reserved
        using (var s1 = _factory.Services.CreateScope())
        {
            var db1 = s1.ServiceProvider.GetRequiredService<AppDbContext>();
            var s = await db1.InventoryStocks.FindAsync(stock.Id);
            s!.ReservedQuantity.Should().Be(5m);
        }

        // Manager rejects order after approval
        var rejResp = await mgrClient.PostAsync($"/api/v1/production-orders/{created.Id}/reject",
            Json(new RejectOrderDto { Reason = "Oven line broke down, aborting batch" }));
        rejResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var rejected = (await ParseAsync<ProductionOrderDto>(rejResp))!;
        rejected.Status.Should().Be("REJECTED");
        rejected.RejectedAt.Should().NotBeNull();

        // Verify reservations released in DB
        using (var s2 = _factory.Services.CreateScope())
        {
            var db2 = s2.ServiceProvider.GetRequiredService<AppDbContext>();
            var s = await db2.InventoryStocks.FindAsync(stock.Id);
            s!.ReservedQuantity.Should().Be(0m);

            var allocs = await db2.ProductionOrderBatchAllocations
                .Where(a => a.ProductionOrderId == created.Id)
                .ToListAsync();
            allocs.Should().AllSatisfy(a => a.Status.Should().Be("RELEASED"));
        }
    }

    [Fact]
    public async Task C2_09_Cancel_Approved_Order_Releases_Reservations_Idempotently()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (recipe, ingredient, _, location) = await SeedActiveRecipeWithIngredientsAsync(db);

        var (_, stock) = await CreateBatchWithStockAsync(db, ingredient.Id, location.Id, 25m, DateTime.UtcNow.AddDays(30));

        var prodClient = await AuthClientAsync(ProductionUser, ProductionPass);
        var createResp = await prodClient.PostAsync("/api/v1/production-orders", Json(new CreateProductionOrderDto
        {
            RecipeId = recipe.Id,
            PlannedOutputQuantity = 10m,
            PlannedDate = DateTime.UtcNow.AddDays(1)
        }));
        var created = (await ParseAsync<ProductionOrderDto>(createResp))!;
        await prodClient.PostAsync($"/api/v1/production-orders/{created.Id}/submit", Json(new TransitionOrderDto()));

        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        await mgrClient.PostAsync($"/api/v1/production-orders/{created.Id}/approve", Json(new TransitionOrderDto()));

        // Production cancels order
        var cancelResp = await prodClient.PostAsync($"/api/v1/production-orders/{created.Id}/cancel",
            Json(new RejectOrderDto { Reason = "Customer order cancelled" }));
        cancelResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var cancelled = (await ParseAsync<ProductionOrderDto>(cancelResp))!;
        cancelled.Status.Should().Be("CANCELLED");
        cancelled.CancelledAt.Should().NotBeNull();

        // Verify stock reserved_quantity dropped back to 0
        using var s1 = _factory.Services.CreateScope();
        var db1 = s1.ServiceProvider.GetRequiredService<AppDbContext>();
        var s = await db1.InventoryStocks.FindAsync(stock.Id);
        s!.ReservedQuantity.Should().Be(0m);

        // Test idempotency of release service
        var resService = s1.ServiceProvider.GetRequiredService<IBatchReservationService>();
        await resService.ReleaseAllocationsForProductionOrderAsync(created.Id, "Duplicate release call");
        s = await db1.InventoryStocks.FindAsync(stock.Id);
        s!.ReservedQuantity.Should().Be(0m); // Never goes negative or corrupts
    }

    [Fact]
    public async Task C2_10_Expired_Approved_Orders_Background_Sweep()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (recipe, ingredient, _, location) = await SeedActiveRecipeWithIngredientsAsync(db);

        var (batch, stock) = await CreateBatchWithStockAsync(db, ingredient.Id, location.Id, 20m, DateTime.UtcNow.AddDays(30), "AVAILABLE", reservedQuantity: 5m);

        var prodUser = await db.Users.FirstOrDefaultAsync(u => u.Username == ProductionUser)
            ?? await db.Users.FirstAsync();
        var mgrUser = await db.Users.FirstOrDefaultAsync(u => u.Username == ManagerUser)
            ?? await db.Users.FirstAsync(u => u.Id != prodUser.Id);

        var expiredOrder = new ProductionOrder
        {
            Id = Guid.NewGuid(),
            OrderNumber = $"PO-EXP-{Guid.NewGuid():N}"[..15],
            RecipeId = recipe.Id,
            RecipeVersion = 1,
            PlannedOutputQuantity = 10m,
            PlannedDate = DateTime.UtcNow.AddDays(-5),
            Status = "APPROVED",
            CreatedById = prodUser.Id,
            ApprovedById = mgrUser.Id,
            ApprovedAt = DateTime.UtcNow.AddHours(-80), // Approved 80 hours ago (> default 72h)
            CreatedAt = DateTime.UtcNow.AddHours(-90),
            UpdatedAt = DateTime.UtcNow.AddHours(-80)
        };
        expiredOrder.Allocations.Add(new ProductionOrderBatchAllocation
        {
            Id = Guid.NewGuid(),
            ProductionOrderId = expiredOrder.Id,
            MaterialId = ingredient.Id,
            BatchId = batch.Id,
            StockId = stock.Id,
            LocationId = location.Id,
            Quantity = 5m,
            Status = "ACTIVE",
            AllocatedAt = DateTime.UtcNow.AddHours(-80),
            CreatedAt = DateTime.UtcNow.AddHours(-80)
        });
        db.ProductionOrders.Add(expiredOrder);
        await db.SaveChangesAsync();

        // Run sweep
        var orderService = scope.ServiceProvider.GetRequiredService<IProductionOrderService>();
        var expiredCount = await orderService.ExpireStaleApprovedOrdersAsync(expiryHours: 72);
        expiredCount.Should().BeGreaterOrEqualTo(1);

        // Verify order is now CANCELLED and stock released
        using var checkScope = _factory.Services.CreateScope();
        var checkDb = checkScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var orderDb = await checkDb.ProductionOrders.FindAsync(expiredOrder.Id);
        orderDb!.Status.Should().Be("CANCELLED");

        var stockDb = await checkDb.InventoryStocks.FindAsync(stock.Id);
        stockDb!.ReservedQuantity.Should().Be(0m);
    }

    [Fact]
    public async Task C2_11_Role_Based_Access_Control()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (recipe, _, _, _) = await SeedActiveRecipeWithIngredientsAsync(db);

        var adminClient = await AuthClientAsync(AdminUser, AdminPass);
        var prodClient = await AuthClientAsync(ProductionUser, ProductionPass);
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);

        // 1. Employee cannot view production orders (403)
        var empGetResp = await empClient.GetAsync("/api/v1/production-orders");
        empGetResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 2. Admin can view production orders (200)
        var adminGetResp = await adminClient.GetAsync("/api/v1/production-orders");
        adminGetResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Manager can view production orders (200)
        var mgrGetResp = await mgrClient.GetAsync("/api/v1/production-orders");
        mgrGetResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Production can view production orders (200)
        var prodGetResp = await prodClient.GetAsync("/api/v1/production-orders");
        prodGetResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}

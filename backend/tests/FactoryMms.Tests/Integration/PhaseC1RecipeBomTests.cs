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
using FactoryMms.Application.DTOs.Recipes;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FactoryMms.Tests.Integration;

public class PhaseC1RecipeBomTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly JsonSerializerOptions _jsonOpts;

    private const string AdminUser = "Admin";
    private const string AdminPass = "5121472";
    private const string ProductionUser = "production";
    private const string ProductionPass = "Production123!";

    public PhaseC1RecipeBomTests(WebApplicationFactory<Program> factory)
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

    [Fact]
    public async Task C1_01_SingleActiveVersionRule_SecondActiveRecipeForSameProduct_IsRejected()
    {
        var client = await AuthClientAsync(AdminUser, AdminPass);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Find or create a test finished good
        var fg = await db.Materials.FirstOrDefaultAsync(m => m.MaterialType == "FINISHED_GOOD")
            ?? throw new InvalidOperationException("No finished good material found in test database.");
        var rm = await db.Materials.FirstOrDefaultAsync(m => m.MaterialType == "RAW_MATERIAL")
            ?? throw new InvalidOperationException("No raw material found in test database.");
        var unit = await db.Units.FirstAsync();

        // Ensure no active recipes exist for this product initially
        var existing = await db.Recipes.Where(r => r.ProductId == fg.Id && r.Status == "ACTIVE").ToListAsync();
        foreach (var r in existing)
        {
            r.Status = "RETIRED";
        }
        await db.SaveChangesAsync();

        // Create Recipe 1
        var createDto1 = new CreateRecipeDto
        {
            ProductId = fg.Id,
            Name = $"Version 1 Test Recipe - {Guid.NewGuid():N}",
            OutputQuantity = 10m,
            OutputUnitId = unit.Id,
            ExpectedYield = 100m,
            Lines = new List<CreateRecipeLineDto>
            {
                new() { MaterialId = rm.Id, Quantity = 5m, UnitId = unit.Id, AllowedWastagePercentage = 0m }
            }
        };

        var resp1 = await client.PostAsync("/api/v1/recipes", Json(createDto1));
        resp1.StatusCode.Should().Be(HttpStatusCode.Created);
        var recipe1 = await ParseAsync<RecipeDto>(resp1);
        recipe1.Should().NotBeNull();

        // Activate Recipe 1
        var actResp1 = await client.PostAsync($"/api/v1/recipes/{recipe1!.Id}/activate", null);
        actResp1.StatusCode.Should().Be(HttpStatusCode.OK);

        // Create Recipe 2 for the same product
        var createDto2 = new CreateRecipeDto
        {
            ProductId = fg.Id,
            Name = $"Version 2 Test Recipe - {Guid.NewGuid():N}",
            OutputQuantity = 20m,
            OutputUnitId = unit.Id,
            ExpectedYield = 100m,
            Lines = new List<CreateRecipeLineDto>
            {
                new() { MaterialId = rm.Id, Quantity = 10m, UnitId = unit.Id, AllowedWastagePercentage = 0m }
            }
        };

        var resp2 = await client.PostAsync("/api/v1/recipes", Json(createDto2));
        resp2.StatusCode.Should().Be(HttpStatusCode.Created);
        var recipe2 = await ParseAsync<RecipeDto>(resp2);
        recipe2.Should().NotBeNull();
        recipe2!.Version.Should().BeGreaterThan(recipe1.Version);

        // Attempt to activate Recipe 2 while Recipe 1 is active -> MUST be rejected with Conflict (409)
        var actResp2 = await client.PostAsync($"/api/v1/recipes/{recipe2.Id}/activate", null);
        actResp2.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Retire Recipe 1
        var retResp1 = await client.PostAsync($"/api/v1/recipes/{recipe1.Id}/retire", null);
        retResp1.StatusCode.Should().Be(HttpStatusCode.OK);

        // Now activate Recipe 2 -> MUST succeed
        var actResp2Retry = await client.PostAsync($"/api/v1/recipes/{recipe2.Id}/activate", null);
        actResp2Retry.StatusCode.Should().Be(HttpStatusCode.OK);
        var activeRecipe = await ParseAsync<RecipeDto>(actResp2Retry);
        activeRecipe!.Status.Should().Be("ACTIVE");
    }

    [Fact]
    public async Task C1_02_CircularRecipe_DirectCycle_IsRejected()
    {
        var client = await AuthClientAsync(AdminUser, AdminPass);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var sf = await db.Materials.FirstOrDefaultAsync(m => m.MaterialType == "SEMI_FINISHED")
            ?? throw new InvalidOperationException("No semi-finished material found.");
        var unit = await db.Units.FirstAsync();

        // Direct self-reference: Product uses itself as an ingredient
        var createDto = new CreateRecipeDto
        {
            ProductId = sf.Id,
            Name = "Direct Circular Recipe",
            OutputQuantity = 10m,
            OutputUnitId = unit.Id,
            ExpectedYield = 100m,
            Lines = new List<CreateRecipeLineDto>
            {
                new() { MaterialId = sf.Id, Quantity = 2m, UnitId = unit.Id, AllowedWastagePercentage = 0m }
            }
        };

        var resp = await client.PostAsync("/api/v1/recipes", Json(createDto));
        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var body = await resp.Content.ReadAsStringAsync();
        body.Should().Contain("Circular");
    }

    [Fact]
    public async Task C1_03_CircularRecipe_IndirectCycle_IsRejected()
    {
        var client = await AuthClientAsync(AdminUser, AdminPass);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var unit = await db.Units.FirstAsync();
        var cat = await db.MaterialCategories.FirstAsync();

        // Create 3 temporary semi-finished materials: MatA -> MatB -> MatC
        var matA = new Material
        {
            Id = Guid.NewGuid(),
            MaterialCode = $"SF-TST-A-{Guid.NewGuid():N}",
            Name = "Test Semi-Finished A",
            CategoryId = cat.Id,
            UnitId = unit.Id,
            MaterialType = "SEMI_FINISHED",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var matB = new Material
        {
            Id = Guid.NewGuid(),
            MaterialCode = $"SF-TST-B-{Guid.NewGuid():N}",
            Name = "Test Semi-Finished B",
            CategoryId = cat.Id,
            UnitId = unit.Id,
            MaterialType = "SEMI_FINISHED",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var matC = new Material
        {
            Id = Guid.NewGuid(),
            MaterialCode = $"SF-TST-C-{Guid.NewGuid():N}",
            Name = "Test Semi-Finished C",
            CategoryId = cat.Id,
            UnitId = unit.Id,
            MaterialType = "SEMI_FINISHED",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        db.Materials.AddRange(matA, matB, matC);
        await db.SaveChangesAsync();

        // Step 1: Create Recipe for C that uses A (C depends on A)
        var recipeC = new Recipe
        {
            Id = Guid.NewGuid(),
            ProductId = matC.Id,
            Name = "Recipe C",
            OutputQuantity = 10m,
            OutputUnitId = unit.Id,
            ExpectedYield = 100m,
            Status = "ACTIVE",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        recipeC.Lines.Add(new RecipeLine
        {
            Id = Guid.NewGuid(),
            RecipeId = recipeC.Id,
            MaterialId = matA.Id,
            Quantity = 1m,
            UnitId = unit.Id
        });
        db.Recipes.Add(recipeC);

        // Step 2: Create Recipe for B that uses C (B depends on C)
        var recipeB = new Recipe
        {
            Id = Guid.NewGuid(),
            ProductId = matB.Id,
            Name = "Recipe B",
            OutputQuantity = 10m,
            OutputUnitId = unit.Id,
            ExpectedYield = 100m,
            Status = "ACTIVE",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        recipeB.Lines.Add(new RecipeLine
        {
            Id = Guid.NewGuid(),
            RecipeId = recipeB.Id,
            MaterialId = matC.Id,
            Quantity = 1m,
            UnitId = unit.Id
        });
        db.Recipes.Add(recipeB);
        await db.SaveChangesAsync();

        // Step 3: Now attempt to create Recipe for A that uses B (A -> B -> C -> A cycle!)
        var createDtoA = new CreateRecipeDto
        {
            ProductId = matA.Id,
            Name = "Recipe A (Cycle)",
            OutputQuantity = 10m,
            OutputUnitId = unit.Id,
            ExpectedYield = 100m,
            Lines = new List<CreateRecipeLineDto>
            {
                new() { MaterialId = matB.Id, Quantity = 2m, UnitId = unit.Id, AllowedWastagePercentage = 0m }
            }
        };

        var respA = await client.PostAsync("/api/v1/recipes", Json(createDtoA));
        respA.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var body = await respA.Content.ReadAsStringAsync();
        body.Should().Contain("Circular");
    }

    [Fact]
    public async Task C1_04_ScalingAndUnitConversionMath_CalculatesExactGrossAndConvertedRequirements()
    {
        var client = await AuthClientAsync(AdminUser, AdminPass);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var fg = await db.Materials.FirstOrDefaultAsync(m => m.MaterialType == "FINISHED_GOOD")
            ?? throw new InvalidOperationException("No finished good material found.");
        
        // Find Kilogram (KG) and Gram (G) units
        var kgUnit = await db.Units.FirstOrDefaultAsync(u => u.Abbreviation == "KG")
            ?? throw new InvalidOperationException("KG unit not found.");
        var gUnit = await db.Units.FirstOrDefaultAsync(u => u.Abbreviation == "G")
            ?? throw new InvalidOperationException("G unit not found.");
        var pcsUnit = await db.Units.FirstOrDefaultAsync(u => u.Abbreviation == "PCS")
            ?? throw new InvalidOperationException("PCS unit not found.");

        // Find a raw material stored in KG (stock unit)
        var rmStoredInKg = await db.Materials.FirstOrDefaultAsync(m => m.MaterialType == "RAW_MATERIAL" && m.UnitId == kgUnit.Id)
            ?? throw new InvalidOperationException("No raw material stored in KG found.");

        // Create a recipe with base output 10 PCS
        // Line uses 500 Grams (G) with 5% allowed wastage
        var createDto = new CreateRecipeDto
        {
            ProductId = fg.Id,
            Name = $"Scaling Math Recipe - {Guid.NewGuid():N}",
            OutputQuantity = 10m,
            OutputUnitId = pcsUnit.Id,
            ExpectedYield = 100m,
            Lines = new List<CreateRecipeLineDto>
            {
                new()
                {
                    MaterialId = rmStoredInKg.Id,
                    Quantity = 500m, // 500 G per 10 PCS batch
                    UnitId = gUnit.Id,
                    AllowedWastagePercentage = 5m // 5% process loss
                }
            }
        };

        var createResp = await client.PostAsync("/api/v1/recipes", Json(createDto));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var recipe = await ParseAsync<RecipeDto>(createResp);

        // Now calculate requirements scaled to 50 PCS output (scaleFactor = 50 / 10 = 5)
        var calcResp = await client.GetAsync($"/api/v1/recipes/{recipe!.Id}/requirements?outputQuantity=50");
        calcResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var scalingResult = await ParseAsync<RecipeScalingResultDto>(calcResp);

        scalingResult.Should().NotBeNull();
        scalingResult!.ScaleFactor.Should().Be(5m);
        scalingResult.TargetOutputQuantity.Should().Be(50m);
        scalingResult.Ingredients.Should().HaveCount(1);

        var ing = scalingResult.Ingredients[0];
        ing.MaterialId.Should().Be(rmStoredInKg.Id);
        ing.ScaledQuantity.Should().Be(2500m); // 500 G * 5 = 2500 G
        ing.AllowedWastagePercentage.Should().Be(5m);
        
        // Gross in recipe unit (G) = 2500 G * (1 + 0.05) = 2625 G
        ing.GrossRequiredInRecipeUnit.Should().Be(2625m);

        // Stock base unit is KG. 1 KG = 1000 G, so 2625 G / 1000 = 2.625 KG
        ing.StockUnitAbbreviation.Should().Be("KG");
        ing.TotalRequiredInStockUnit.Should().Be(2.625m);
    }

    [Fact]
    public async Task C1_05_ShortageWarning_IdentifiesDeficitWhenAvailableStockIsInsufficient()
    {
        var client = await AuthClientAsync(AdminUser, AdminPass);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var fg = await db.Materials.FirstOrDefaultAsync(m => m.MaterialType == "FINISHED_GOOD")
            ?? throw new InvalidOperationException("No finished good material found.");
        var rm = await db.Materials.FirstOrDefaultAsync(m => m.MaterialType == "RAW_MATERIAL")
            ?? throw new InvalidOperationException("No raw material found.");
        var unit = await db.Units.FirstAsync();

        var createDto = new CreateRecipeDto
        {
            ProductId = fg.Id,
            Name = $"Shortage Check Recipe - {Guid.NewGuid():N}",
            OutputQuantity = 1m,
            OutputUnitId = unit.Id,
            ExpectedYield = 100m,
            Lines = new List<CreateRecipeLineDto>
            {
                new()
                {
                    MaterialId = rm.Id,
                    Quantity = 10000m, // Huge quantity exceeding available stock
                    UnitId = rm.UnitId,
                    AllowedWastagePercentage = 0m
                }
            }
        };

        var createResp = await client.PostAsync("/api/v1/recipes", Json(createDto));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var recipe = await ParseAsync<RecipeDto>(createResp);

        var calcResp = await client.GetAsync($"/api/v1/recipes/{recipe!.Id}/requirements?outputQuantity=10");
        calcResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var scalingResult = await ParseAsync<RecipeScalingResultDto>(calcResp);

        scalingResult.Should().NotBeNull();
        scalingResult!.HasShortage.Should().BeTrue();

        var ing = scalingResult.Ingredients[0];
        ing.IsShort.Should().BeTrue();
        ing.ShortageQuantity.Should().BeGreaterThan(0m);
        ing.WarningMessage.Should().NotBeNullOrWhiteSpace();
        ing.WarningMessage.Should().StartWith("Short by");
    }

    [Fact]
    public async Task C1_06_Permissions_AdminManagesRecipes_CannotCreateProduction()
    {
        // 1. Admin can manage recipes
        var adminClient = await AuthClientAsync(AdminUser, AdminPass);
        var recipeListResp = await adminClient.GetAsync("/api/v1/recipes");
        recipeListResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. Admin cannot create production orders (Segregation of Duties)
        // Check Admin user permissions directly in DB
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var adminUser = await db.Users
            .Include(u => u.Roles).ThenInclude(r => r.Permissions)
            .FirstOrDefaultAsync(u => u.Username.ToLower() == "admin");

        adminUser.Should().NotBeNull();
        var allAdminPerms = adminUser!.Roles.SelectMany(r => r.Permissions).Select(p => p.Name).ToList();

        allAdminPerms.Should().Contain("recipe.manage");
        allAdminPerms.Should().NotContain("production.create", "Admin must not perform production operations (Segregation of Duties)");
    }

    [Fact]
    public async Task C1_07_Permissions_ProductionCannotManageRecipes_CanViewAndCreateProduction()
    {
        // 1. Production user can view recipes
        var prodClient = await AuthClientAsync(ProductionUser, ProductionPass);
        var viewResp = await prodClient.GetAsync("/api/v1/recipes");
        viewResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. Production user cannot manage recipes (creating new recipe returns 403 Forbidden)
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var fg = await db.Materials.FirstOrDefaultAsync(m => m.MaterialType == "FINISHED_GOOD")!;
        var unit = await db.Units.FirstAsync();

        var createDto = new CreateRecipeDto
        {
            ProductId = fg!.Id,
            Name = "Unauthorized Production Recipe",
            OutputQuantity = 10m,
            OutputUnitId = unit.Id,
            Lines = new List<CreateRecipeLineDto>()
        };

        var postResp = await prodClient.PostAsync("/api/v1/recipes", Json(createDto));
        postResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 3. Verify Production role has production.create and production.view
        var prodUser = await db.Users
            .Include(u => u.Roles).ThenInclude(r => r.Permissions)
            .FirstOrDefaultAsync(u => u.Username.ToLower() == "production");

        prodUser.Should().NotBeNull();
        var allProdPerms = prodUser!.Roles.SelectMany(r => r.Permissions).Select(p => p.Name).ToList();

        allProdPerms.Should().Contain("production.create");
        allProdPerms.Should().Contain("production.view");
        allProdPerms.Should().NotContain("recipe.manage");
    }

    [Fact]
    public async Task C1_08_RoleMigration_StartupStep_EnsuresProductionRoleAndPermissionsExist()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Verify permissions exist in database
        var recipeManagePerm = await db.Permissions.FirstOrDefaultAsync(p => p.Name == "recipe.manage");
        var prodCreatePerm = await db.Permissions.FirstOrDefaultAsync(p => p.Name == "production.create");
        var prodViewPerm = await db.Permissions.FirstOrDefaultAsync(p => p.Name == "production.view");

        recipeManagePerm.Should().NotBeNull();
        prodCreatePerm.Should().NotBeNull();
        prodViewPerm.Should().NotBeNull();

        // Verify PRODUCTION role exists and has correct permissions
        var prodRole = await db.Roles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Name == "PRODUCTION");
        prodRole.Should().NotBeNull();
        prodRole!.Permissions.Select(p => p.Name).Should().Contain(new[] { "production.create", "production.view" });

        // Verify Demo Recipes were seeded
        var demoRecipes = await db.Recipes.Include(r => r.Product).ToListAsync();
        demoRecipes.Should().NotBeEmpty();
        demoRecipes.Any(r => r.Name.Contains("Chocolate Cake")).Should().BeTrue();
        demoRecipes.Any(r => r.Name.Contains("Gulab Jamun")).Should().BeTrue();
        demoRecipes.Any(r => r.Name.Contains("Barfi")).Should().BeTrue();
        demoRecipes.Any(r => r.Name.Contains("Ladoo")).Should().BeTrue();
        demoRecipes.Any(r => r.Name.Contains("Bread Dough")).Should().BeTrue();
    }

    [Fact]
    public async Task C1_09_SingleActiveVersionRule_SecondActiveInsert_FailsAtDatabaseLevel()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var fg = await db.Materials.FirstOrDefaultAsync(m => m.MaterialType == "FINISHED_GOOD")
            ?? throw new InvalidOperationException("No finished good material found.");
        var unit = await db.Units.FirstAsync();

        // Ensure clean state for this product
        var existing = await db.Recipes.Where(r => r.ProductId == fg.Id && r.Status == "ACTIVE").ToListAsync();
        foreach (var r in existing)
        {
            r.Status = "RETIRED";
        }
        await db.SaveChangesAsync();

        // 1. Insert first ACTIVE recipe directly into DB
        var recipe1 = new Recipe
        {
            Id = Guid.NewGuid(),
            ProductId = fg.Id,
            Name = "Direct DB Recipe 1 - Active",
            OutputQuantity = 10m,
            OutputUnitId = unit.Id,
            ExpectedYield = 100m,
            Version = 10,
            Status = "ACTIVE",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Recipes.Add(recipe1);
        await db.SaveChangesAsync();

        // 2. Insert second ACTIVE recipe directly for SAME product
        var recipe2 = new Recipe
        {
            Id = Guid.NewGuid(),
            ProductId = fg.Id,
            Name = "Direct DB Recipe 2 - Duplicate Active",
            OutputQuantity = 20m,
            OutputUnitId = unit.Id,
            ExpectedYield = 100m,
            Version = 11,
            Status = "ACTIVE",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Recipes.Add(recipe2);

        // 3. SaveChangesAsync must throw DbUpdateException due to idx_recipes_single_active_per_product unique violation
        var act = () => db.SaveChangesAsync();
        var ex = await act.Should().ThrowAsync<DbUpdateException>();
        ex.WithInnerException<Npgsql.PostgresException>()
            .WithMessage("*idx_recipes_single_active_per_product*");
    }

    [Fact]
    public async Task C1_10_MaterialSpecificBagConversion_ConvertsCorrectlyForConfiguredMaterial()
    {
        var client = await AuthClientAsync(AdminUser, AdminPass);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Verify that NO global BAG -> KG conversion exists in the database
        var bagUnit = await db.Units.FirstOrDefaultAsync(u => u.Abbreviation == "BAG")
            ?? throw new InvalidOperationException("BAG unit not found.");
        var kgUnit = await db.Units.FirstOrDefaultAsync(u => u.Abbreviation == "KG")
            ?? throw new InvalidOperationException("KG unit not found.");

        var globalBagKg = await db.UnitConversions
            .FirstOrDefaultAsync(c => c.MaterialId == null && c.FromUnitId == bagUnit.Id && c.ToUnitId == kgUnit.Id);
        globalBagKg.Should().BeNull("Global BAG -> KG conversion must be removed to prevent incorrect inheritance");

        // Verify RM-SUG-001 has a material-specific conversion BAG -> KG = 50
        var sugar = await db.Materials.FirstOrDefaultAsync(m => m.MaterialCode == "RM-SUG-001")
            ?? throw new InvalidOperationException("RM-SUG-001 not found.");
        sugar.UnitId.Should().Be(bagUnit.Id, "Sugar stock unit must be BAG");

        var sugarConversion = await db.UnitConversions
            .FirstOrDefaultAsync(c => c.MaterialId == sugar.Id && c.FromUnitId == bagUnit.Id && c.ToUnitId == kgUnit.Id);
        sugarConversion.Should().NotBeNull("RM-SUG-001 must have a material-specific BAG -> KG conversion");
        sugarConversion!.Factor.Should().Be(50m);

        // Find finished good to create test recipe
        var fg = await db.Materials.FirstOrDefaultAsync(m => m.MaterialType == "FINISHED_GOOD")
            ?? throw new InvalidOperationException("Finished good not found.");
        var pcsUnit = await db.Units.FirstOrDefaultAsync(u => u.Abbreviation == "PCS")
            ?? throw new InvalidOperationException("PCS unit not found.");

        // Create recipe using 100 KG of sugar for 10 PCS finished good (10 KG/piece, 0% wastage)
        var createDto = new CreateRecipeDto
        {
            ProductId = fg.Id,
            Name = $"Sugar Conversion Test Recipe - {Guid.NewGuid():N}",
            OutputQuantity = 10m,
            OutputUnitId = pcsUnit.Id,
            ExpectedYield = 100m,
            Lines = new List<CreateRecipeLineDto>
            {
                new()
                {
                    MaterialId = sugar.Id,
                    Quantity = 100m, // 100 KG in recipe
                    UnitId = kgUnit.Id,
                    AllowedWastagePercentage = 0m
                }
            }
        };

        var createResp = await client.PostAsync("/api/v1/recipes", Json(createDto));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var recipe = await ParseAsync<RecipeDto>(createResp);
        recipe.Should().NotBeNull();

        // Calculate requirements for outputQuantity = 10 (scaleFactor = 1)
        // Gross required in recipe unit = 100 KG
        // Stock unit is BAG. Conversion factor is 50 KG/BAG -> TotalRequiredInStockUnit = 100 / 50 = 2 BAG
        var calcResp = await client.GetAsync($"/api/v1/recipes/{recipe!.Id}/requirements?outputQuantity=10");
        calcResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await ParseAsync<RecipeScalingResultDto>(calcResp);
        result.Should().NotBeNull();

        var sugarLine = result!.Ingredients.FirstOrDefault(i => i.MaterialId == sugar.Id);
        sugarLine.Should().NotBeNull();
        sugarLine!.RecipeUnitAbbreviation.Should().Be("KG");
        sugarLine.StockUnitAbbreviation.Should().Be("BAG");
        sugarLine.GrossRequiredInRecipeUnit.Should().Be(100m);
        sugarLine.TotalRequiredInStockUnit.Should().Be(2m, "100 KG of sugar must convert to exactly 2 BAG via material-specific factor 50");
    }

    [Fact]
    public async Task C1_11_UnconfiguredBagMaterial_FailsSafelyWithClearValidationError()
    {
        var client = await AuthClientAsync(AdminUser, AdminPass);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var bagUnit = await db.Units.FirstOrDefaultAsync(u => u.Abbreviation == "BAG")
            ?? throw new InvalidOperationException("BAG unit not found.");
        var kgUnit = await db.Units.FirstOrDefaultAsync(u => u.Abbreviation == "KG")
            ?? throw new InvalidOperationException("KG unit not found.");
        var cat = await db.MaterialCategories.FirstAsync();
        var fg = await db.Materials.FirstOrDefaultAsync(m => m.MaterialType == "FINISHED_GOOD")
            ?? throw new InvalidOperationException("Finished good not found.");

        // Create an unconfigured material with stock unit BAG and NO material-specific conversion
        var unconfiguredMat = new Material
        {
            Id = Guid.NewGuid(),
            MaterialCode = $"RM-BAG-UNCONF-{Guid.NewGuid():N}"[..18],
            Name = "Unconfigured Bag Material Without Conversion",
            CategoryId = cat.Id,
            UnitId = bagUnit.Id, // Stocked in BAG
            MaterialType = "RAW_MATERIAL",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Materials.Add(unconfiguredMat);
        await db.SaveChangesAsync();

        // Create recipe using this material in KG (requires BAG <-> KG conversion)
        var createDto = new CreateRecipeDto
        {
            ProductId = fg.Id,
            Name = $"Unconfigured Bag Test Recipe - {Guid.NewGuid():N}",
            OutputQuantity = 10m,
            OutputUnitId = fg.UnitId,
            ExpectedYield = 100m,
            Lines = new List<CreateRecipeLineDto>
            {
                new()
                {
                    MaterialId = unconfiguredMat.Id,
                    Quantity = 25m, // 25 KG
                    UnitId = kgUnit.Id,
                    AllowedWastagePercentage = 0m
                }
            }
        };

        var createResp = await client.PostAsync("/api/v1/recipes", Json(createDto));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var recipe = await ParseAsync<RecipeDto>(createResp);
        recipe.Should().NotBeNull();

        // Attempting to calculate requirements MUST fail safely because no conversion exists
        // (no silent universal BAG->KG fallback should be applied)
        var calcResp = await client.GetAsync($"/api/v1/recipes/{recipe!.Id}/requirements?outputQuantity=10");
        calcResp.StatusCode.Should().Be(HttpStatusCode.BadRequest, "Calculation must fail safely when no material-specific BAG conversion is configured");

        var body = await calcResp.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var message = doc.RootElement.GetProperty("message").GetString();
        message.Should().NotBeNull();
        message.Should().Contain("Cannot convert recipe unit 'KG' to stock unit 'BAG'");
        message.Should().Contain("No unit conversion entry exists in the system");
    }
}


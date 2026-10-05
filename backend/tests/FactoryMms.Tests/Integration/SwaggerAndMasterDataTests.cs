using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Auth;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.MasterData;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FactoryMms.Tests.Integration;

public class SwaggerAndMasterDataTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly JsonSerializerOptions _jsonOptions;

    public SwaggerAndMasterDataTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("DB_PASSWORD", "8ETj7@Zv");
        Environment.SetEnvironmentVariable("JWT_SECRET", "super_secret_jwt_key_factory_material_tracking_system_2026_secure!");
        Environment.SetEnvironmentVariable("SWAGGER_ENABLED", "true");

        _factory = factory;
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        _jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    }

    private StringContent Json(object obj) =>
        new(JsonSerializer.Serialize(obj), Encoding.UTF8, "application/json");

    private async Task<string> GetTokenAsync(string username, string password)
    {
        var response = await _client.PostAsync("/api/v1/auth/login", Json(new LoginRequestDto
        {
            UsernameOrEmail = username,
            Password = password
        }));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<ApiResponse<LoginResponseDto>>(json, _jsonOptions);
        result.Should().NotBeNull();
        result!.Data.Should().NotBeNull();
        return result.Data!.AccessToken;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(string username, string password)
    {
        var token = await GetTokenAsync(username, password);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    // =========================================================
    // PART A: SWAGGER SPEC & BEARER SCHEME
    // =========================================================
    [Fact]
    public async Task SwaggerJson_ShouldReturn_200_And_ContainBearerScheme()
    {
        var response = await _client.GetAsync("/swagger/v1/swagger.json");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        root.TryGetProperty("openapi", out var openapi).Should().BeTrue();
        root.TryGetProperty("components", out var components).Should().BeTrue();
        components.TryGetProperty("securitySchemes", out var securitySchemes).Should().BeTrue();
        securitySchemes.TryGetProperty("Bearer", out var bearer).Should().BeTrue();

        bearer.GetProperty("type").GetString().Should().Be("http");
        bearer.GetProperty("scheme").GetString().Should().BeEquivalentTo("bearer");
    }

    [Fact]
    public async Task Root_ShouldRedirect_ToSwagger_InDevelopment()
    {
        var response = await _client.GetAsync("/");
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location.Should().NotBeNull();
        response.Headers.Location!.ToString().Should().Be("/swagger");
    }

    // =========================================================
    // PART B: MASTER DATA ENDPOINTS & RULES
    // =========================================================

    [Fact]
    public async Task MasterData_Unauthenticated_ShouldReturn_401()
    {
        var anonClient = _factory.CreateClient();

        var getRes = await anonClient.GetAsync("/api/v1/categories");
        getRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var postRes = await anonClient.PostAsync("/api/v1/categories", Json(new CreateCategoryDto { Name = "Test" }));
        postRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task MasterData_WriteByNonAdmin_ShouldReturn_403()
    {
        var employeeClient = await CreateAuthenticatedClientAsync("employee", "Employee123!");

        // Employee can read
        var getRes = await employeeClient.GetAsync("/api/v1/categories");
        getRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Employee CANNOT create category
        var postRes = await employeeClient.PostAsync("/api/v1/categories", Json(new CreateCategoryDto { Name = "Unauthorized Category" }));
        postRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Category_CRUD_And_Validation_ShouldWork()
    {
        var adminClient = await CreateAuthenticatedClientAsync("Admin", "5121472");
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var categoryName = $"Category_{uniqueSuffix}";

        // 1. Validation error on empty name (400)
        var invalidRes = await adminClient.PostAsync("/api/v1/categories", Json(new CreateCategoryDto { Name = "" }));
        invalidRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 2. Create category (201)
        var createRes = await adminClient.PostAsync("/api/v1/categories", Json(new CreateCategoryDto
        {
            Name = categoryName,
            Description = "Automated test category"
        }));
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await createRes.Content.ReadFromJsonAsync<ApiResponse<CategoryDto>>(_jsonOptions))!.Data!;
        created.Name.Should().Be(categoryName);
        created.IsActive.Should().BeTrue();

        // 3. Duplicate name (409)
        var dupRes = await adminClient.PostAsync("/api/v1/categories", Json(new CreateCategoryDto { Name = categoryName.ToLower() }));
        dupRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 4. Get by ID (200)
        var getByIdRes = await adminClient.GetAsync($"/api/v1/categories/{created.Id}");
        getByIdRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 5. Update (200)
        var updatedName = $"{categoryName}_Updated";
        var updateRes = await adminClient.PutAsync($"/api/v1/categories/{created.Id}", Json(new UpdateCategoryDto
        {
            Name = updatedName,
            Description = "Updated description"
        }));
        updateRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 6. Deactivate (200)
        var statusRes = await adminClient.PatchAsync($"/api/v1/categories/{created.Id}/status", Json(new StatusUpdateDto { IsActive = false }));
        statusRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var deactivated = (await statusRes.Content.ReadFromJsonAsync<ApiResponse<CategoryDto>>(_jsonOptions))!.Data!;
        deactivated.IsActive.Should().BeFalse();

        // 7. Verify inactive category does not show in lookups
        var lookupRes = await adminClient.GetAsync("/api/v1/lookups/categories");
        lookupRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var lookups = (await lookupRes.Content.ReadFromJsonAsync<ApiResponse<List<LookupDto>>>(_jsonOptions))!.Data!;
        lookups.Should().NotContain(l => l.Id == created.Id);
    }

    [Fact]
    public async Task Unit_CRUD_And_DuplicateAbbr_ShouldReturn_409()
    {
        var adminClient = await CreateAuthenticatedClientAsync("Admin", "5121472");
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..6];
        var unitName = $"Unit_{uniqueSuffix}";
        var unitAbbr = $"U_{uniqueSuffix}".ToUpperInvariant();

        // 1. Create Unit (201)
        var createRes = await adminClient.PostAsync("/api/v1/units", Json(new CreateUnitDto
        {
            Name = unitName,
            Abbreviation = unitAbbr
        }));
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await createRes.Content.ReadFromJsonAsync<ApiResponse<UnitDto>>(_jsonOptions))!.Data!;
        created.Abbreviation.Should().Be(unitAbbr);

        // 2. Duplicate abbreviation (409)
        var dupRes = await adminClient.PostAsync("/api/v1/units", Json(new CreateUnitDto
        {
            Name = $"Another_{uniqueSuffix}",
            Abbreviation = unitAbbr
        }));
        dupRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 3. Paginated list
        var listRes = await adminClient.GetAsync($"/api/v1/units?search={unitAbbr}");
        listRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var list = (await listRes.Content.ReadFromJsonAsync<ApiResponse<PagedResult<UnitDto>>>(_jsonOptions))!.Data!;
        list.Items.Should().Contain(u => u.Id == created.Id);
    }

    [Fact]
    public async Task Material_Create_ShouldCreate_ZeroStock_And_AuditRow()
    {
        var adminClient = await CreateAuthenticatedClientAsync("Admin", "5121472");
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..6];
        var code = $"MAT-{uniqueSuffix}".ToUpperInvariant();

        // Use seeded category and unit
        var catRes = await adminClient.GetAsync("/api/v1/lookups/categories");
        var categories = (await catRes.Content.ReadFromJsonAsync<ApiResponse<List<LookupDto>>>(_jsonOptions))!.Data!;
        categories.Should().NotBeEmpty();
        var catId = categories[0].Id;

        var unitRes = await adminClient.GetAsync("/api/v1/lookups/units");
        var units = (await unitRes.Content.ReadFromJsonAsync<ApiResponse<List<LookupDto>>>(_jsonOptions))!.Data!;
        units.Should().NotBeEmpty();
        var unitId = units[0].Id;

        // 1. Create Material (201)
        var createRes = await adminClient.PostAsync("/api/v1/materials", Json(new CreateMaterialDto
        {
            MaterialCode = code,
            Name = $"Test Material {uniqueSuffix}",
            Description = "Automated test material",
            CategoryId = catId,
            UnitId = unitId,
            MinimumStock = 15m,
            MaximumStock = 100m
        }));
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await createRes.Content.ReadFromJsonAsync<ApiResponse<MaterialDto>>(_jsonOptions))!.Data!;
        created.MaterialCode.Should().Be(code);
        created.CurrentStock.Should().Be(0m, "Newly created materials must have zero initial stock");
        created.IsLowStock.Should().BeTrue("Current stock (0) is below minimum stock (15)");

        // 2. Verify inventory_stock row exists in DB
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FactoryMms.Infrastructure.Data.AppDbContext>();
            var stock = await db.InventoryStocks.FirstOrDefaultAsync(s => s.MaterialId == created.Id);
            stock.Should().NotBeNull();
            stock!.Quantity.Should().Be(0m);

            // 3. Verify audit log was created
            var audit = await db.AuditLogs.FirstOrDefaultAsync(a => a.EntityName == "Material" && a.EntityId == created.Id);
            audit.Should().NotBeNull();
            audit!.Action.Should().Be("CREATE");
        }

        // 4. Duplicate material code -> 409
        var dupRes = await adminClient.PostAsync("/api/v1/materials", Json(new CreateMaterialDto
        {
            MaterialCode = code,
            Name = "Duplicate Material",
            CategoryId = catId,
            UnitId = unitId,
            MinimumStock = 10m
        }));
        dupRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 5. Filter lowStock=true
        var lowStockRes = await adminClient.GetAsync($"/api/v1/materials?search={code}&lowStock=true");
        lowStockRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var lowStockList = (await lowStockRes.Content.ReadFromJsonAsync<ApiResponse<PagedResult<MaterialDto>>>(_jsonOptions))!.Data!;
        lowStockList.Items.Should().Contain(m => m.Id == created.Id);
    }

    [Fact]
    public async Task Supplier_Vehicle_Driver_CRUD_ShouldWork()
    {
        var adminClient = await CreateAuthenticatedClientAsync("Admin", "5121472");
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..6];

        // 1. Supplier
        var supName = $"Supplier_{uniqueSuffix}";
        var supRes = await adminClient.PostAsync("/api/v1/suppliers", Json(new CreateSupplierDto
        {
            Name = supName,
            ContactPerson = "Test Contact",
            Phone = "+1 555-9999",
            Email = "test@supplier.com",
            Address = "123 Test St"
        }));
        supRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var sup = (await supRes.Content.ReadFromJsonAsync<ApiResponse<SupplierDto>>(_jsonOptions))!.Data!;
        sup.Name.Should().Be(supName);

        // Duplicate supplier -> 409
        var dupSupRes = await adminClient.PostAsync("/api/v1/suppliers", Json(new CreateSupplierDto { Name = supName }));
        dupSupRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 2. Vehicle
        var vehNumber = $"VEH-{uniqueSuffix}".ToUpperInvariant();
        var vehRes = await adminClient.PostAsync("/api/v1/vehicles", Json(new CreateVehicleDto
        {
            VehicleNumber = vehNumber,
            VehicleType = "Van",
            Description = "Test Van"
        }));
        vehRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var veh = (await vehRes.Content.ReadFromJsonAsync<ApiResponse<VehicleDto>>(_jsonOptions))!.Data!;
        veh.VehicleNumber.Should().Be(vehNumber);

        // Duplicate vehicle -> 409
        var dupVehRes = await adminClient.PostAsync("/api/v1/vehicles", Json(new CreateVehicleDto { VehicleNumber = vehNumber }));
        dupVehRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 3. Driver
        var drvRes = await adminClient.PostAsync("/api/v1/drivers", Json(new CreateDriverDto
        {
            Name = $"Driver {uniqueSuffix}",
            Phone = "+1 555-8888",
            LicenseNumber = $"LIC-{uniqueSuffix}"
        }));
        drvRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var drv = (await drvRes.Content.ReadFromJsonAsync<ApiResponse<DriverDto>>(_jsonOptions))!.Data!;
        drv.Name.Should().Contain("Driver");
    }

    [Fact]
    public async Task Lookups_AllEndpoints_ShouldReturn_200_WithData()
    {
        var employeeClient = await CreateAuthenticatedClientAsync("employee", "Employee123!");

        var catRes = await employeeClient.GetAsync("/api/v1/lookups/categories");
        catRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var unitRes = await employeeClient.GetAsync("/api/v1/lookups/units");
        unitRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var matRes = await employeeClient.GetAsync("/api/v1/lookups/materials");
        matRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var supRes = await employeeClient.GetAsync("/api/v1/lookups/suppliers");
        supRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var vehRes = await employeeClient.GetAsync("/api/v1/lookups/vehicles");
        vehRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var drvRes = await employeeClient.GetAsync("/api/v1/lookups/drivers");
        drvRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}

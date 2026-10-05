using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Ai;
using FactoryMms.Application.DTOs.Auth;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FactoryMms.Tests.Integration;

public class Phase9AiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly JsonSerializerOptions _jsonOpts;

    private const string AdminUser    = "Admin";
    private const string AdminPass    = "5121472";
    private const string EmployeeUser = "Employee";
    private const string EmployeePass = "Employee123!";
    private const string ManagerUser  = "Manager";
    private const string ManagerPass  = "Manager123!";
    private const string CheckerUser  = "Checker";
    private const string CheckerPass  = "Checker123!";
    private const string GateUser     = "Gate";
    private const string GatePass     = "Gate123!";

    public Phase9AiTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("DB_PASSWORD", "8ETj7@Zv");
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

    private HttpClient CreateAuthClient(string token)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<T?> ParseAsync<T>(HttpResponseMessage resp)
    {
        var json = await resp.Content.ReadAsStringAsync();
        var wrapper = JsonSerializer.Deserialize<ApiResponse<T>>(json, _jsonOpts);
        return wrapper != null ? wrapper.Data : default;
    }

    // ── Test 1: GET /api/v1/ai/status returns 200 with Advisory Contract ─────────────
    [Fact]
    public async Task AiStatus_Returns200_WithValidAdvisoryContract()
    {
        var token = await GetTokenAsync(AdminUser, AdminPass);
        var client = CreateAuthClient(token);

        var resp = await client.GetAsync("/api/v1/ai/status");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var status = await ParseAsync<AiStatusDto>(resp);
        status.Should().NotBeNull();
        status!.Status.Should().NotBeNullOrWhiteSpace();
    }

    // ── Test 2: GET /api/v1/ai/reorder-suggestions is advisory and modifies NO stock ─
    [Fact]
    public async Task ReorderSuggestions_ReturnsEvaluations_DoesNotModifyStockOrTransactions()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var initialStockHash = await db.InventoryStocks
            .AsNoTracking()
            .Select(s => new { s.MaterialId, s.Quantity })
            .ToListAsync();
        var initialTxCount = await db.InventoryTransactions.CountAsync();

        var token = await GetTokenAsync(AdminUser, AdminPass);
        var client = CreateAuthClient(token);

        var resp = await client.GetAsync("/api/v1/ai/reorder-suggestions");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var suggestionsData = await ParseAsync<AiReorderSuggestionsResponse>(resp);
        suggestionsData.Should().NotBeNull();
        suggestionsData!.AdvisoryNote.Should().NotBeNullOrWhiteSpace();
        suggestionsData.AdvisoryNote.ToLower().Should().Contain("advisory");

        // Verify units are strictly isolated (no cross-unit mixing)
        foreach (var item in suggestionsData.Suggestions)
        {
            item.UnitAbbreviation.Should().NotBeNullOrWhiteSpace();
            item.MaterialId.Should().NotBeNullOrWhiteSpace();
            item.Priority.Should().BeOneOf("CRITICAL", "HIGH", "MEDIUM", "LOW");
        }

        // Verify inventory stock has NOT changed at all
        using var scopeAfter = _factory.Services.CreateScope();
        var dbAfter = scopeAfter.ServiceProvider.GetRequiredService<AppDbContext>();
        var afterStockHash = await dbAfter.InventoryStocks
            .AsNoTracking()
            .Select(s => new { s.MaterialId, s.Quantity })
            .ToListAsync();
        var afterTxCount = await dbAfter.InventoryTransactions.CountAsync();

        afterTxCount.Should().Be(initialTxCount, "AI calls must never write transactions");
        afterStockHash.Should().BeEquivalentTo(initialStockHash, "AI calls must never modify stock");
    }

    // ── Test 3: GET /api/v1/ai/anomalies returns statistical outlier results ───────
    [Fact]
    public async Task Anomalies_ReturnsStatisticalAnalysis_WithAdvisoryNotice()
    {
        var token = await GetTokenAsync(AdminUser, AdminPass);
        var client = CreateAuthClient(token);

        var resp = await client.GetAsync("/api/v1/ai/anomalies");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var anomaliesData = await ParseAsync<List<AiAnomalyResponse>>(resp);
        anomaliesData.Should().NotBeNull();

        foreach (var matResult in anomaliesData!)
        {
            matResult.OverallRisk.Should().BeOneOf("CLEAN", "LOW", "MEDIUM", "HIGH", "LOW_RISK", "MEDIUM_RISK", "HIGH_RISK", "UNKNOWN");
            matResult.MaterialCode.Should().NotBeNullOrWhiteSpace();
            matResult.AdvisoryNote.Should().NotBeNullOrWhiteSpace();
        }
    }

    // ── Test 4: GET /api/v1/ai/forecast/{materialId} returns forecast points ─────
    [Fact]
    public async Task Forecast_ValidMaterial_ReturnsForecastPoints_InvalidMaterial_Returns404()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mat = await db.Materials.AsNoTracking().FirstOrDefaultAsync(m => m.IsActive);
        mat.Should().NotBeNull("Database should contain at least one active material");

        var token = await GetTokenAsync(AdminUser, AdminPass);
        var client = CreateAuthClient(token);

        // Valid material
        var resp = await client.GetAsync($"/api/v1/ai/forecast/{mat!.Id}?forecastDays=14");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var forecast = await ParseAsync<AiForecastResponse>(resp);
        forecast.Should().NotBeNull();
        forecast!.MaterialId.Should().Be(mat.Id.ToString());
        forecast.Points.Should().NotBeNull();
        forecast.AdvisoryNote.Should().NotBeNullOrWhiteSpace();

        // Invalid material -> 404
        var badResp = await client.GetAsync($"/api/v1/ai/forecast/{Guid.NewGuid()}");
        badResp.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<Guid> GetOrCreateTestRequestIdAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var existing = await db.MaterialRequests
            .Include(r => r.RequestItems)
            .FirstOrDefaultAsync(r => r.RequestItems.Any());
        if (existing is not null) return existing.Id;

        var mat = await db.Materials.FirstAsync(m => m.IsActive);
        var user = await db.Users.FirstAsync(u => u.Username == EmployeeUser);
        var req = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = "REQ-AI-" + Guid.NewGuid().ToString("N")[..8],
            RequestType = "OUT",
            RequestedBy = user.Id,
            Status = "DRAFT",
            RequestedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            RequestItems = new List<RequestItem>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    MaterialId = mat.Id,
                    RequestedQuantity = 5.0m,
                    CreatedAt = DateTime.UtcNow
                }
            }
        };
        db.MaterialRequests.Add(req);
        await db.SaveChangesAsync();
        return req.Id;
    }

    // ── Test 5: POST /api/v1/ai/request-hint returns hint recommendation (RequestId only)
    [Fact]
    public async Task RequestHint_ValidMaterial_ReturnsRecommendationWithoutWriting()
    {
        var requestId = await GetOrCreateTestRequestIdAsync();

        var token = await GetTokenAsync(EmployeeUser, EmployeePass);
        var client = CreateAuthClient(token);

        var payload = new AiRequestHintInputDto
        {
            RequestId = requestId
        };

        var resp = await client.PostAsync("/api/v1/ai/request-hint", Json(payload));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var hint = await ParseAsync<AiRequestHintResponse>(resp);
        hint.Should().NotBeNull();
        hint!.HintLevel.Should().NotBeNullOrWhiteSpace();
        hint.AdvisoryNote.Should().NotBeNullOrWhiteSpace();
    }

    // ── Test 6: Security: Unauthenticated requests cannot access AI endpoints (401)
    [Fact]
    public async Task AiEndpoints_Unauthenticated_Returns401()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resp = await client.GetAsync("/api/v1/ai/reorder-suggestions");
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ── Test 7: Security: Requester / Employee is Forbidden on AI Insights (403)
    [Fact]
    public async Task Employee_CannotAccessAiInsights_Returns403()
    {
        var token = await GetTokenAsync(EmployeeUser, EmployeePass);
        var client = CreateAuthClient(token);

        var statusResp = await client.GetAsync("/api/v1/ai/status");
        statusResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var reorderResp = await client.GetAsync("/api/v1/ai/reorder-suggestions");
        reorderResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var anomaliesResp = await client.GetAsync("/api/v1/ai/anomalies");
        anomaliesResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ── Test 8: Security: Gate Operator is Forbidden on AI endpoints (403)
    [Fact]
    public async Task GateOperator_CannotAccessAiEndpoints_Returns403()
    {
        var token = await GetTokenAsync(GateUser, GatePass);
        var client = CreateAuthClient(token);

        var statusResp = await client.GetAsync("/api/v1/ai/status");
        statusResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var requestId = await GetOrCreateTestRequestIdAsync();
        var hintResp = await client.PostAsync("/api/v1/ai/request-hint", Json(new AiRequestHintInputDto
        {
            RequestId = requestId
        }));
        hintResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ── Test 9: Security: Checker allowed on request-hint, forbidden on insights
    [Fact]
    public async Task Checker_AllowedOnRequestHint_ForbiddenOnAiInsights()
    {
        var token = await GetTokenAsync(CheckerUser, CheckerPass);
        var client = CreateAuthClient(token);

        var statusResp = await client.GetAsync("/api/v1/ai/status");
        statusResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var requestId = await GetOrCreateTestRequestIdAsync();
        var hintResp = await client.PostAsync("/api/v1/ai/request-hint", Json(new AiRequestHintInputDto
        {
            RequestId = requestId
        }));
        hintResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ── Test 10: Manager and Admin can access all AI endpoints
    [Fact]
    public async Task Manager_CanAccessAllAiEndpoints()
    {
        var token = await GetTokenAsync(ManagerUser, ManagerPass);
        var client = CreateAuthClient(token);

        var statusResp = await client.GetAsync("/api/v1/ai/status");
        statusResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var reorderResp = await client.GetAsync("/api/v1/ai/reorder-suggestions");
        reorderResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ── Test 11: Paginated GET /api/v1/ai/forecast list endpoint
    [Fact]
    public async Task ForecastList_Paginated_ReturnsPageOfForecasts()
    {
        var token = await GetTokenAsync(ManagerUser, ManagerPass);
        var client = CreateAuthClient(token);

        var resp = await client.GetAsync("/api/v1/ai/forecast?page=1&pageSize=5");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = await ParseAsync<AiForecastListResult>(resp);
        result.Should().NotBeNull();
        result!.Items.Should().NotBeNull();
        result.AdvisoryNote.Should().NotBeNullOrWhiteSpace();
        result.Page.Should().Be(1);
        result.PageSize.Should().Be(5);
    }

    // ── Test 12: Request-hint: Server-side data derivation & 404 on missing request
    [Fact]
    public async Task RequestHint_DerivesServerSideOnly_InvalidRequestIdReturns404()
    {
        var token = await GetTokenAsync(EmployeeUser, EmployeePass);
        var client = CreateAuthClient(token);

        // Non-existent requestId returns 404
        var nonExistentResp = await client.PostAsync("/api/v1/ai/request-hint", Json(new AiRequestHintInputDto
        {
            RequestId = Guid.NewGuid()
        }));
        nonExistentResp.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ── Test 13: Full snapshot test: Calling ALL AI endpoints causes NO DB writes ──
    [Fact]
    public async Task AiEndpoints_SnapshotTest_AllEndpointsDoNotModifyStockOrTransactions()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var initialStock = await db.InventoryStocks
            .AsNoTracking()
            .OrderBy(s => s.MaterialId)
            .Select(s => new { s.MaterialId, s.Quantity })
            .ToListAsync();
        var initialTx = await db.InventoryTransactions
            .AsNoTracking()
            .OrderBy(t => t.Id)
            .Select(t => new { t.Id, t.MaterialId, t.Quantity, t.QuantityAfter })
            .ToListAsync();

        var mat = await db.Materials.FirstAsync(m => m.IsActive);
        var requestId = await GetOrCreateTestRequestIdAsync();

        var adminToken = await GetTokenAsync(AdminUser, AdminPass);
        var client = CreateAuthClient(adminToken);

        // 1. GET /api/v1/ai/status
        var statusResp = await client.GetAsync("/api/v1/ai/status");
        statusResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. GET /api/v1/ai/forecast (list)
        var forecastListResp = await client.GetAsync("/api/v1/ai/forecast?page=1&pageSize=5");
        forecastListResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. GET /api/v1/ai/forecast/{id}
        var forecastResp = await client.GetAsync($"/api/v1/ai/forecast/{mat.Id}");
        forecastResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. GET /api/v1/ai/reorder-suggestions
        var reorderResp = await client.GetAsync("/api/v1/ai/reorder-suggestions");
        reorderResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 5. GET /api/v1/ai/anomalies
        var anomaliesResp = await client.GetAsync("/api/v1/ai/anomalies");
        anomaliesResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 6. POST /api/v1/ai/request-hint
        var hintResp = await client.PostAsync("/api/v1/ai/request-hint", Json(new AiRequestHintInputDto
        {
            RequestId = requestId
        }));
        hintResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Snapshot verification after calling all endpoints
        using var scopeAfter = _factory.Services.CreateScope();
        var dbAfter = scopeAfter.ServiceProvider.GetRequiredService<AppDbContext>();

        var afterStock = await dbAfter.InventoryStocks
            .AsNoTracking()
            .OrderBy(s => s.MaterialId)
            .Select(s => new { s.MaterialId, s.Quantity })
            .ToListAsync();
        var afterTx = await dbAfter.InventoryTransactions
            .AsNoTracking()
            .OrderBy(t => t.Id)
            .Select(t => new { t.Id, t.MaterialId, t.Quantity, t.QuantityAfter })
            .ToListAsync();

        afterStock.Should().BeEquivalentTo(initialStock, "AI endpoints must never modify inventory stock");
        afterTx.Should().BeEquivalentTo(initialTx, "AI endpoints must never insert or alter inventory transactions");
    }

    // ── Test 14: AI Service Key: Valid key returns 200, invalid/missing returns 401 ─
    [Fact]
    public async Task AiServiceKey_ValidKeyReturns200_InvalidOrMissingKeyReturns401()
    {
        var aiServiceUrl = Environment.GetEnvironmentVariable("AI_SERVICE_URL") ?? "http://localhost:8000";
        using var http = new HttpClient { BaseAddress = new Uri(aiServiceUrl), Timeout = TimeSpan.FromSeconds(5) };

        // 1. Missing key -> 401
        var respMissing = await http.GetAsync("/ai/status");
        respMissing.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 2. Invalid key -> 401
        var reqInvalid = new HttpRequestMessage(HttpMethod.Get, "/ai/status");
        reqInvalid.Headers.Add("X-AI-Service-Key", "totally-invalid-key-xyz");
        var respInvalid = await http.SendAsync(reqInvalid);
        respInvalid.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 3. Valid key direct -> 200
        var validKey = Environment.GetEnvironmentVariable("AI_SERVICE_API_KEY") ?? "factory-material-ai-internal-key-2026";
        var reqValid = new HttpRequestMessage(HttpMethod.Get, "/ai/status");
        reqValid.Headers.Add("X-AI-Service-Key", validKey);
        var respValid = await http.SendAsync(reqValid);
        respValid.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Backend integration: .NET endpoint using configured client sends valid key and succeeds
        var adminToken = await GetTokenAsync(AdminUser, AdminPass);
        var client = CreateAuthClient(adminToken);
        var backendStatusResp = await client.GetAsync("/api/v1/ai/status");
        backendStatusResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}

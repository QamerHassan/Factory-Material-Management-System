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
using FactoryMms.Application.DTOs.Reports;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace FactoryMms.Tests.Integration;

/// <summary>
/// Phase 10.5 — Backend chart aggregation endpoint tests.
/// Verifies the GET /api/v1/reports/dashboard endpoint returns
/// well-formed data with correct field types and no cross-unit quantity sums.
/// </summary>
public class Phase10DashboardAggregationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly JsonSerializerOptions _jsonOpts;

    private const string AdminUser   = "Admin";
    private const string AdminPass   = "5121472";
    private const string ManagerUser = "Manager";
    private const string ManagerPass = "Manager123!";
    private const string GateUser    = "gate";
    private const string GatePass    = "Gate123!";

    public Phase10DashboardAggregationTests(WebApplicationFactory<Program> factory)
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
        var body = await resp.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<ApiResponse<LoginResponseDto>>(body, _jsonOpts);
        return result?.Data?.AccessToken ?? throw new InvalidOperationException($"Login failed for {username}");
    }

    private HttpClient CreateAuthClient(string token)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    // ── Test 1: Dashboard endpoint role guard ──────────────────────────────────

    [Fact]
    public async Task DashboardSummary_Unauthenticated_Returns401()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resp = await client.GetAsync("/api/v1/reports/dashboard");
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task DashboardSummary_GateOperatorRole_Returns403()
    {
        var token = await GetTokenAsync(GateUser, GatePass);
        var client = CreateAuthClient(token);
        var resp = await client.GetAsync("/api/v1/reports/dashboard");
        // Gate operator is not ADMIN or MANAGER, so should be 403
        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ── Test 2: Shape validation ───────────────────────────────────────────────

    [Fact]
    public async Task DashboardSummary_AdminAuth_ReturnsWellFormedResponse()
    {
        var token = await GetTokenAsync(AdminUser, AdminPass);
        var client = CreateAuthClient(token);

        var resp = await client.GetAsync("/api/v1/reports/dashboard");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await resp.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<ApiResponse<DashboardSummaryDto>>(body, _jsonOpts);

        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();

        var data = result.Data!;

        // All integer counts should be non-negative
        data.TotalRequestsToday.Should().BeGreaterThanOrEqualTo(0);
        data.TotalRequestsThisMonth.Should().BeGreaterThanOrEqualTo(0);
        data.PendingCheckCount.Should().BeGreaterThanOrEqualTo(0);
        data.PendingApprovalCount.Should().BeGreaterThanOrEqualTo(0);
        data.ReadyForGateCount.Should().BeGreaterThanOrEqualTo(0);
        data.CompletedToday.Should().BeGreaterThanOrEqualTo(0);
        data.RejectedToday.Should().BeGreaterThanOrEqualTo(0);

        // Inventory counts
        data.ActiveMaterials.Should().BeGreaterThanOrEqualTo(0);
        data.LowStockMaterials.Should().BeGreaterThanOrEqualTo(0);
        data.OutOfStockMaterials.Should().BeGreaterThanOrEqualTo(0);
        data.OverstockMaterials.Should().BeGreaterThanOrEqualTo(0);

        // Movement counts (never cross-unit quantities)
        data.MovementsTodayInCount.Should().BeGreaterThanOrEqualTo(0);
        data.MovementsTodayOutCount.Should().BeGreaterThanOrEqualTo(0);

        // Activity list should be present (may be empty)
        data.Last7DaysActivity.Should().NotBeNull();
        data.TopMaterialsThisMonth.Should().NotBeNull();
    }

    [Fact]
    public async Task DashboardSummary_ManagerAuth_ReturnsWellFormedResponse()
    {
        var token = await GetTokenAsync(ManagerUser, ManagerPass);
        var client = CreateAuthClient(token);

        var resp = await client.GetAsync("/api/v1/reports/dashboard");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await resp.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<ApiResponse<DashboardSummaryDto>>(body, _jsonOpts);
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
    }

    // ── Test 3: Last7DaysActivity structure ────────────────────────────────────

    [Fact]
    public async Task DashboardSummary_Last7DaysActivity_DateFormatAndCountsNonNegative()
    {
        var token = await GetTokenAsync(AdminUser, AdminPass);
        var client = CreateAuthClient(token);

        var resp = await client.GetAsync("/api/v1/reports/dashboard");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await resp.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<ApiResponse<DashboardSummaryDto>>(body, _jsonOpts);
        var activity = result!.Data!.Last7DaysActivity;

        // Should have ≤ 7 entries
        activity.Count.Should().BeLessThanOrEqualTo(7);

        foreach (var point in activity)
        {
            // Date must be parseable as yyyy-MM-dd
            DateTime.TryParse(point.Date, out _).Should().BeTrue(
                $"Activity point date '{point.Date}' must be a parseable date");

            // Counts must be non-negative
            point.InCount.Should().BeGreaterThanOrEqualTo(0,
                $"InCount for {point.Date} must be non-negative");
            point.OutCount.Should().BeGreaterThanOrEqualTo(0,
                $"OutCount for {point.Date} must be non-negative");
        }
    }

    // ── Test 4: TopMaterials per-unit safety ──────────────────────────────────

    [Fact]
    public async Task DashboardSummary_TopMaterials_NoCrossUnitSums()
    {
        var token = await GetTokenAsync(AdminUser, AdminPass);
        var client = CreateAuthClient(token);

        var resp = await client.GetAsync("/api/v1/reports/dashboard");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await resp.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<ApiResponse<DashboardSummaryDto>>(body, _jsonOpts);
        var top = result!.Data!.TopMaterialsThisMonth;

        // At most 10 entries
        top.Count.Should().BeLessThanOrEqualTo(10);

        foreach (var mat in top)
        {
            // Each entry must carry its unit so charts can label correctly
            mat.UnitAbbreviation.Should().NotBeNullOrWhiteSpace(
                $"Material '{mat.MaterialName}' must have UnitAbbreviation for chart labelling");
            mat.MaterialName.Should().NotBeNullOrWhiteSpace();
            mat.MovementCount.Should().BeGreaterThanOrEqualTo(0);
            mat.TotalIn.Should().BeGreaterThanOrEqualTo(0);
            mat.TotalOut.Should().BeGreaterThanOrEqualTo(0);
        }
    }

    // ── Test 5: Consistency checks ─────────────────────────────────────────────

    [Fact]
    public async Task DashboardSummary_StockCounts_ConsistentWithStockReport()
    {
        var token = await GetTokenAsync(AdminUser, AdminPass);
        var client = CreateAuthClient(token);

        // Fetch both endpoints
        var dashResp  = await client.GetAsync("/api/v1/reports/dashboard");
        var stockResp = await client.GetAsync("/api/v1/reports/stock");

        dashResp.StatusCode.Should().Be(HttpStatusCode.OK);
        stockResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var dashBody  = await dashResp.Content.ReadAsStringAsync();
        var stockBody = await stockResp.Content.ReadAsStringAsync();

        var dashResult  = JsonSerializer.Deserialize<ApiResponse<DashboardSummaryDto>>(dashBody, _jsonOpts);
        var stockResult = JsonSerializer.Deserialize<ApiResponse<StockReportResult>>(stockBody, _jsonOpts);

        var dash  = dashResult!.Data!;
        var stock = stockResult!.Data!;

        // LowStock and OutOfStock counts should match between the two endpoints
        // (They query the same data source)
        dash.LowStockMaterials.Should().Be(stock.LowStockCount,
            "dashboard and stock-report low-stock counts must agree");
        dash.OutOfStockMaterials.Should().Be(stock.OutOfStockCount,
            "dashboard and stock-report out-of-stock counts must agree");
        dash.OverstockMaterials.Should().Be(stock.OverStockCount,
            "dashboard and stock-report overstock counts must agree");
    }

    // ── Test 6: Dashboard repeated calls idempotent ───────────────────────────

    [Fact]
    public async Task DashboardSummary_CalledTwiceWithNoChanges_ReturnsIdenticalCounts()
    {
        var token = await GetTokenAsync(AdminUser, AdminPass);
        var client = CreateAuthClient(token);

        var resp1 = await client.GetAsync("/api/v1/reports/dashboard");
        var resp2 = await client.GetAsync("/api/v1/reports/dashboard");

        resp1.StatusCode.Should().Be(HttpStatusCode.OK);
        resp2.StatusCode.Should().Be(HttpStatusCode.OK);

        var body1 = await resp1.Content.ReadAsStringAsync();
        var body2 = await resp2.Content.ReadAsStringAsync();

        var r1 = JsonSerializer.Deserialize<ApiResponse<DashboardSummaryDto>>(body1, _jsonOpts)!.Data!;
        var r2 = JsonSerializer.Deserialize<ApiResponse<DashboardSummaryDto>>(body2, _jsonOpts)!.Data!;

        // All read-only counts must be identical (no side effects)
        r1.PendingCheckCount.Should().Be(r2.PendingCheckCount);
        r1.PendingApprovalCount.Should().Be(r2.PendingApprovalCount);
        r1.ReadyForGateCount.Should().Be(r2.ReadyForGateCount);
        r1.ActiveMaterials.Should().Be(r2.ActiveMaterials);
        r1.LowStockMaterials.Should().Be(r2.LowStockMaterials);
        r1.OutOfStockMaterials.Should().Be(r2.OutOfStockMaterials);
        r1.Last7DaysActivity.Count.Should().Be(r2.Last7DaysActivity.Count);
    }
}

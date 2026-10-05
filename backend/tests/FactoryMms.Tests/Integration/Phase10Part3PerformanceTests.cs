using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Auth;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.MasterData;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FactoryMms.Tests.Integration;

/// <summary>
/// Part 3 — Performance and Scalability
/// 1. List endpoints p95 < 500 ms.
/// 2. Pagination max-page-size enforcement across list endpoints.
/// 3. CSV streaming export performance and integrity.
/// 4. Dashboard latency < 500 ms.
/// </summary>
public class Phase10Part3PerformanceTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly JsonSerializerOptions _jsonOpts;

    private const string AdminUser  = "Admin";
    private const string AdminPass  = "5121472";

    public Phase10Part3PerformanceTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("DB_PASSWORD", "8ETj7@Zv");
        Environment.SetEnvironmentVariable("JWT_SECRET", "super_secret_jwt_key_factory_material_tracking_system_2026_secure!");
        Environment.SetEnvironmentVariable("SWAGGER_ENABLED", "true");

        _factory = factory;
        _jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    }

    private StringContent Json(object obj) =>
        new(JsonSerializer.Serialize(obj), Encoding.UTF8, "application/json");

    private async Task<HttpClient> AuthClientAsync()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resp = await client.PostAsync("/api/v1/auth/login",
            Json(new LoginRequestDto { UsernameOrEmail = AdminUser, Password = AdminPass }));
        resp.IsSuccessStatusCode.Should().BeTrue();
        var body = await resp.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var token = doc.RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;

        var authClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        authClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return authClient;
    }

    // ── Test 1: List endpoints response time p95 < 500ms ─────────────────────
    [Theory]
    [InlineData("/api/v1/materials?page=1&pageSize=20")]
    [InlineData("/api/v1/requests?page=1&pageSize=20")]
    [InlineData("/api/v1/inventory/stock?page=1&pageSize=20")]
    [InlineData("/api/v1/audit-logs?page=1&pageSize=20")]
    public async Task ListEndpoints_ResponseTime_P95_Under500ms(string url)
    {
        var client = await AuthClientAsync();

        // 2 Warmup calls to eliminate JIT compilation / EF connection initialization latency
        var w1 = await client.GetAsync(url);
        w1.StatusCode.Should().Be(HttpStatusCode.OK);
        var w2 = await client.GetAsync(url);
        w2.StatusCode.Should().Be(HttpStatusCode.OK);

        var latencies = new List<long>();

        // 5 benchmark iterations
        for (int i = 0; i < 5; i++)
        {
            var sw = Stopwatch.StartNew();
            var resp = await client.GetAsync(url);
            sw.Stop();
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            latencies.Add(sw.ElapsedMilliseconds);
        }

        latencies.Sort();
        // 95th percentile
        var p95 = latencies[Math.Min((int)Math.Floor(0.95 * latencies.Count), latencies.Count - 1)];
        p95.Should().BeLessThan(500, $"P95 latency for {url} must be < 500 ms (measured: {p95} ms)");
    }

    // ── Test 2: Pagination enforces maximum page size ────────────────────────
    [Fact]
    public async Task Pagination_MaterialsList_EnforcesMaxPageSize()
    {
        var client = await AuthClientAsync();

        var resp = await client.GetAsync("/api/v1/materials?page=1&pageSize=5000");
        resp.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.BadRequest);

        if (resp.StatusCode == HttpStatusCode.OK)
        {
            var body = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(body);
            var pageSize = doc.RootElement.GetProperty("data").GetProperty("pageSize").GetInt32();
            pageSize.Should().BeLessThanOrEqualTo(100, "Materials list must cap pageSize to at most 100");
        }
    }

    [Fact]
    public async Task Pagination_AuditLogs_EnforcesMaxPageSize()
    {
        var client = await AuthClientAsync();

        var resp = await client.GetAsync("/api/v1/audit-logs?page=1&pageSize=9999");
        resp.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.BadRequest);

        if (resp.StatusCode == HttpStatusCode.OK)
        {
            var body = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(body);
            var pageSize = doc.RootElement.GetProperty("data").GetProperty("pageSize").GetInt32();
            pageSize.Should().BeLessThanOrEqualTo(100, "Audit logs list must cap pageSize to at most 100");
        }
    }

    // ── Test 3: CSV Export streaming performance ────────────────────────────
    [Fact]
    public async Task Export_Stock_CompletesFast_AndReturnsStreamingCsv()
    {
        var client = await AuthClientAsync();

        // Warmup
        await client.GetAsync("/api/v1/reports/stock/export");

        var sw = Stopwatch.StartNew();
        var resp = await client.GetAsync("/api/v1/reports/stock/export");
        sw.Stop();

        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        resp.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        sw.ElapsedMilliseconds.Should().BeLessThan(1000, "Export streaming should start within 1000 ms");

        var content = await resp.Content.ReadAsStringAsync();
        content.Should().NotBeEmpty();
        content.Should().Contain("MaterialCode");
    }

    [Fact]
    public async Task Export_Movements_CompletesFast_AndReturnsStreamingCsv()
    {
        var client = await AuthClientAsync();

        // Warmup
        await client.GetAsync("/api/v1/reports/movements/export");

        var sw = Stopwatch.StartNew();
        var resp = await client.GetAsync("/api/v1/reports/movements/export");
        sw.Stop();

        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        resp.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        sw.ElapsedMilliseconds.Should().BeLessThan(1000, "Movements export should stream within 1000 ms");

        var content = await resp.Content.ReadAsStringAsync();
        content.Should().NotBeEmpty();
        content.Should().Contain("Seq,Date,Type,RequestNo");
    }

    // ── Test 4: Dashboard summary latency < 500ms ───────────────────────────
    [Fact]
    public async Task Dashboard_Summary_Latency_Under500ms()
    {
        var client = await AuthClientAsync();

        // Warmup
        await client.GetAsync("/api/v1/reports/dashboard");

        var sw = Stopwatch.StartNew();
        var resp = await client.GetAsync("/api/v1/reports/dashboard");
        sw.Stop();

        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        sw.ElapsedMilliseconds.Should().BeLessThan(500, $"Dashboard latency must be < 500 ms (measured: {sw.ElapsedMilliseconds} ms)");
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FactoryMms.Api.Controllers;
using FactoryMms.Application.DTOs.Auth;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Inventory;
using FactoryMms.Application.DTOs.Reports;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using FactoryMms.Infrastructure.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FactoryMms.Tests.Integration;

public class Phase8ReportTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly JsonSerializerOptions _jsonOpts;

    private const string AdminUser     = "Admin";
    private const string AdminPass     = "5121472";
    private const string ManagerUser   = "Manager";
    private const string ManagerPass   = "Manager123!";
    private const string EmployeeUser  = "Employee";
    private const string EmployeePass  = "Employee123!";
    private const string GateUser      = "gate";
    private const string GatePass      = "Gate123!";

    public Phase8ReportTests(WebApplicationFactory<Program> factory)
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

    // ── Test 1: Audit logs role guards ──────────────────────────────────────────
    [Fact]
    public async Task AuditLogs_RoleGuards_AdminAllowed_OthersForbidden_Unauth401()
    {
        var unauthClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var unauthResp = await unauthClient.GetAsync("/api/v1/audit-logs");
        unauthResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var adminToken = await GetTokenAsync(AdminUser, AdminPass);
        var adminClient = CreateAuthClient(adminToken);
        var adminResp = await adminClient.GetAsync("/api/v1/audit-logs?pageSize=5");
        adminResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var managerToken = await GetTokenAsync(ManagerUser, ManagerPass);
        var managerClient = CreateAuthClient(managerToken);
        var managerResp = await managerClient.GetAsync("/api/v1/audit-logs");
        managerResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var empToken = await GetTokenAsync(EmployeeUser, EmployeePass);
        var empClient = CreateAuthClient(empToken);
        var empResp = await empClient.GetAsync("/api/v1/audit-logs");
        empResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ── Test 2: Reports role guards ─────────────────────────────────────────────
    [Fact]
    public async Task Reports_RoleGuards_AdminAndManagerAllowed_EmployeeForbidden()
    {
        var unauthClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var unauthResp = await unauthClient.GetAsync("/api/v1/reports/dashboard");
        unauthResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var adminToken = await GetTokenAsync(AdminUser, AdminPass);
        var adminClient = CreateAuthClient(adminToken);
        var adminResp = await adminClient.GetAsync("/api/v1/reports/dashboard");
        adminResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var managerToken = await GetTokenAsync(ManagerUser, ManagerPass);
        var managerClient = CreateAuthClient(managerToken);
        var managerResp = await managerClient.GetAsync("/api/v1/reports/dashboard");
        managerResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var empToken = await GetTokenAsync(EmployeeUser, EmployeePass);
        var empClient = CreateAuthClient(empToken);
        var empResp = await empClient.GetAsync("/api/v1/reports/dashboard");
        empResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var gateToken = await GetTokenAsync(GateUser, GatePass);
        var gateClient = CreateAuthClient(gateToken);
        var gateResp = await gateClient.GetAsync("/api/v1/reports/dashboard");
        gateResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ── Test 3: Dashboard metrics do not mix cross-unit sums ────────────────────
    [Fact]
    public async Task Dashboard_Metrics_ProvideCountsWithoutCrossUnitSums()
    {
        var adminToken = await GetTokenAsync(AdminUser, AdminPass);
        var adminClient = CreateAuthClient(adminToken);

        var resp = await adminClient.GetAsync("/api/v1/reports/dashboard");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await resp.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<ApiResponse<DashboardSummaryDto>>(body, _jsonOpts);

        result.Should().NotBeNull();
        result!.Data.Should().NotBeNull();
        var data = result.Data!;

        data.ActiveMaterials.Should().BeGreaterThan(0);
        data.MovementsTodayInCount.Should().BeGreaterThanOrEqualTo(0);
        data.MovementsTodayOutCount.Should().BeGreaterThanOrEqualTo(0);
        data.Last7DaysActivity.Should().HaveCount(7);

        // Daily activity points use counts
        foreach (var p in data.Last7DaysActivity)
        {
            p.InCount.Should().BeGreaterThanOrEqualTo(0);
            p.OutCount.Should().BeGreaterThanOrEqualTo(0);
        }
    }

    // ── Test 4: CSV formula injection mitigation helper ────────────────────────
    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("+12345", "'+12345")]
    [InlineData("-cmd|' /C calc'!A0", "'-cmd|' /C calc'!A0")]
    [InlineData("@SUM(A1:A10)", "'@SUM(A1:A10)")]
    [InlineData("\tmalicious", "'\tmalicious")]
    [InlineData("\rmalicious", "\"'\rmalicious\"")]
    [InlineData("Safe Material Name", "Safe Material Name")]
    [InlineData("Steel, Rolled", "\"Steel, Rolled\"")]
    public void CsvEscape_FormulaInjection_PrefixesSpecialCharsWithSingleQuote(string input, string expected)
    {
        var escaped = ReportsController.EscapeCsv(input);
        escaped.Should().Be(expected);
    }

    // ── Test 5: CSV exports return valid CSV with correct headers ───────────────
    [Fact]
    public async Task Reports_CsvExports_ReturnValidCsvFile()
    {
        var adminToken = await GetTokenAsync(AdminUser, AdminPass);
        var adminClient = CreateAuthClient(adminToken);

        // Stock CSV
        var stockCsvResp = await adminClient.GetAsync("/api/v1/reports/stock/export");
        stockCsvResp.StatusCode.Should().Be(HttpStatusCode.OK);
        stockCsvResp.Content.Headers.ContentType?.MediaType.Should().Be("text/csv");
        var stockCsv = await stockCsvResp.Content.ReadAsStringAsync();
        stockCsv.Should().StartWith("MaterialCode,MaterialName,Category,CurrentStock,Unit,MinStock,MaxStock,Status,LastMovement");

        // Movement CSV
        var moveCsvResp = await adminClient.GetAsync("/api/v1/reports/movements/export?pageSize=10");
        moveCsvResp.StatusCode.Should().Be(HttpStatusCode.OK);
        moveCsvResp.Content.Headers.ContentType?.MediaType.Should().Be("text/csv");
        var moveCsv = await moveCsvResp.Content.ReadAsStringAsync();
        moveCsv.Should().StartWith("Seq,Date,Type,RequestNo,MaterialCode,MaterialName,Category,Quantity,Unit,Before,After,PerformedBy");
    }

    // ── Test 6: Audit log masks password and token secrets ──────────────────────
    [Fact]
    public void AuditLog_Masking_SensitiveFieldsAreMaskedInPayload()
    {
        var sensitivePayload = new
        {
            Username = "johndoe",
            PasswordHash = "AQAAAAEAACcQAAAAEJ38827492847",
            RefreshToken = "rt_sample_token_secret_12345",
            SecretKey = "sk_prod_live_abc123",
            SafeField = "RegularValue"
        };

        var json = AuditLogService.SerializeAndMask(sensitivePayload);
        json.Should().NotBeNull();
        json.Should().NotContain("AQAAAAEAACcQAAAAEJ38827492847");
        json.Should().NotContain("rt_sample_token_secret_12345");
        json.Should().NotContain("sk_prod_live_abc123");
        json.Should().Contain("***MASKED***");
        json.Should().Contain("RegularValue");
    }

    // ── Test 7: Phase 7 StockStatus helper reuse ────────────────────────────────
    [Fact]
    public void StockStatus_Compute_ReturnsPhase7StatusConstants()
    {
        StockStatus.Compute(0, 10, 100).Should().Be(StockStatus.OutOfStock);
        StockStatus.Compute(5, 10, 100).Should().Be(StockStatus.Low);
        StockStatus.Compute(50, 10, 100).Should().Be(StockStatus.Ok);
        StockStatus.Compute(150, 10, 100).Should().Be(StockStatus.Overstock);
    }

    // ── Test 8: Notifications unread count and read marking ─────────────────────
    [Fact]
    public async Task Notifications_UnreadCount_AndMarkAllAsRead_Succeeds()
    {
        var empToken = await GetTokenAsync(EmployeeUser, EmployeePass);
        var empClient = CreateAuthClient(empToken);

        var unreadResp = await empClient.GetAsync("/api/v1/notifications/unread-count");
        unreadResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var readAllResp = await empClient.PostAsync("/api/v1/notifications/read-all", null);
        readAllResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var countAfter = await (await empClient.GetAsync("/api/v1/notifications/unread-count"))
            .Content.ReadAsStringAsync();
        var parsed = JsonSerializer.Deserialize<ApiResponse<int>>(countAfter, _jsonOpts);
        parsed?.Data.Should().Be(0);
    }

    // ── Test 9: Single notification mark-as-read ────────────────────────────────
    [Fact]
    public async Task Notifications_SingleMarkAsRead_Succeeds()
    {
        var empToken = await GetTokenAsync(EmployeeUser, EmployeePass);
        var empClient = CreateAuthClient(empToken);

        Guid notifId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var empUser = await db.Users.FirstAsync(u => u.Username.ToLower() == EmployeeUser.ToLower());
            var notif = new Notification
            {
                Id = Guid.NewGuid(),
                UserId = empUser.Id,
                Title = "Test Single Read",
                Message = "Test message for single mark as read",
                NotificationType = "TEST",
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            };
            db.Notifications.Add(notif);
            await db.SaveChangesAsync();
            notifId = notif.Id;
        }

        var readResp = await empClient.PostAsync($"/api/v1/notifications/{notifId}/read", null);
        readResp.StatusCode.Should().Be(HttpStatusCode.OK);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var notif = await db.Notifications.FindAsync(notifId);
            notif.Should().NotBeNull();
            notif!.IsRead.Should().BeTrue();
        }
    }

    // ── Test 10: Notification filter (all vs unread) ────────────────────────────
    [Fact]
    public async Task Notifications_Filter_AllAndUnread_ReturnsCorrectSets()
    {
        var empToken = await GetTokenAsync(EmployeeUser, EmployeePass);
        var empClient = CreateAuthClient(empToken);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var empUser = await db.Users.FirstAsync(u => u.Username.ToLower() == EmployeeUser.ToLower());
            db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = empUser.Id,
                Title = "Unread Notification",
                Message = "Testing unread filter",
                NotificationType = "TEST",
                IsRead = false,
                CreatedAt = DateTime.UtcNow.AddMinutes(6)
            });
            db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = empUser.Id,
                Title = "Read Notification",
                Message = "Testing read filter",
                NotificationType = "TEST",
                IsRead = true,
                CreatedAt = DateTime.UtcNow.AddMinutes(5)
            });
            await db.SaveChangesAsync();
        }

        // Unread only: must only contain unread items
        var unreadResp = await empClient.GetAsync("/api/v1/notifications?unread=true&pageSize=50");
        unreadResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var unreadBody = await unreadResp.Content.ReadAsStringAsync();
        var unreadResult = JsonSerializer.Deserialize<ApiResponse<PagedResult<NotificationDto>>>(unreadBody, _jsonOpts);
        unreadResult.Should().NotBeNull();
        unreadResult!.Data!.Items.Should().NotBeEmpty();
        unreadResult.Data.Items.Should().OnlyContain(n => !n.IsRead);

        // All notifications: includes read items
        var allResp = await empClient.GetAsync("/api/v1/notifications?pageSize=50");
        allResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var allBody = await allResp.Content.ReadAsStringAsync();
        var allResult = JsonSerializer.Deserialize<ApiResponse<PagedResult<NotificationDto>>>(allBody, _jsonOpts);
        allResult.Should().NotBeNull();
        allResult!.Data!.Items.Should().Contain(n => n.IsRead);
    }

    // ── Test 11: Reconcile run creates audit log visible in Admin audit endpoint ──
    [Fact]
    public async Task ReconcileRun_CreatesAuditLogEntry_VisibleInAdminAuditLogEndpoint()
    {
        var adminToken = await GetTokenAsync(AdminUser, AdminPass);
        var adminClient = CreateAuthClient(adminToken);

        var reconcileResp = await adminClient.PostAsync("/api/v1/inventory/reconcile", null);
        reconcileResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var auditResp = await adminClient.GetAsync("/api/v1/audit-logs?pageSize=20");
        auditResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var auditBody = await auditResp.Content.ReadAsStringAsync();
        var auditResult = JsonSerializer.Deserialize<ApiResponse<PagedResult<AuditLogDto>>>(auditBody, _jsonOpts);
        auditResult.Should().NotBeNull();
        auditResult!.Data!.Items.Should().Contain(a =>
            a.Action == "INVENTORY_RECONCILE" || a.EntityName == "InventoryReconciliation");
    }
}

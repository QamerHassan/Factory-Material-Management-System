using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Auth;
using FactoryMms.Application.DTOs.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using FactoryMms.Infrastructure.Services;

namespace FactoryMms.Tests.Integration;

public class AuthControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly JsonSerializerOptions _jsonOptions;

    public AuthControllerTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("DB_PASSWORD", "8ETj7@Zv");
        Environment.SetEnvironmentVariable("JWT_SECRET", "super_secret_jwt_key_factory_material_tracking_system_2026_secure!");

        _factory = factory;
        _client = factory.CreateClient();
        _jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    }

    private StringContent Json(object obj) =>
        new(JsonSerializer.Serialize(obj), Encoding.UTF8, "application/json");

    // =========================================================
    // SMOKE TEST: DB Connection + 21 required tables
    // =========================================================
    [Fact]
    public async Task DbHealth_ShouldReturn_Connected_WithAllTables()
    {
        var response = await _client.GetAsync("/health/db");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        root.GetProperty("connected").GetBoolean().Should().BeTrue();
        root.GetProperty("database").GetString().Should().StartWith("FactoryManagementSystem");
        root.GetProperty("tableCount").GetInt32().Should().BeGreaterThanOrEqualTo(21);

        var missingTables = root.GetProperty("missingTables");
        missingTables.GetArrayLength().Should().Be(0, "all 21 required tables must exist");
    }

    // =========================================================
    // SMOKE TEST: 5 Roles exist
    // =========================================================
    [Fact]
    public async Task Roles_ShouldContain_FiveRequiredRoles()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FactoryMms.Infrastructure.Data.AppDbContext>();

        var roles = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(dbContext.Roles);

        var expectedRoles = new[] { "ADMIN", "EMPLOYEE", "CHECKER", "MANAGER", "GATE_OPERATOR" };
        foreach (var expectedRole in expectedRoles)
        {
            roles.Should().Contain(r => r.Name == expectedRole,
                $"Role '{expectedRole}' must exist in the database");
        }
    }

    // =========================================================
    // Authentication tests
    // =========================================================
    [Fact]
    public async Task Login_WithValidCredentials_ReturnsTokens()
    {
        var loginReq = new { usernameOrEmail = "Admin", password = "5121472" };
        var response = await _client.PostAsync("/api/v1/auth/login", Json(loginReq));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponseDto>>(_jsonOptions);
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data!.AccessToken.Should().NotBeNullOrEmpty();
        result.Data.RefreshToken.Should().NotBeNullOrEmpty();
        result.Data.User.Username.Should().Be("Admin");
        result.Data.User.Roles.Should().Contain("ADMIN");
        result.Data.User.Permissions.Should().Contain("user.manage");
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("ADMIN")]
    [InlineData("Admin")]
    public async Task Login_WithCaseInsensitiveAdminUsername_ReturnsTokens(string usernameVariant)
    {
        var loginReq = new { usernameOrEmail = usernameVariant, password = "5121472" };
        var response = await _client.PostAsync("/api/v1/auth/login", Json(loginReq));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponseDto>>(_jsonOptions);
        result!.Success.Should().BeTrue();
        result.Data!.AccessToken.Should().NotBeNullOrEmpty();
        result.Data.User.Roles.Should().Contain("ADMIN");
    }

    [Fact]
    public async Task Login_WithOldAdminPassword_Returns401()
    {
        var loginReq = new { usernameOrEmail = "Admin", password = "Admin123!" };
        var response = await _client.PostAsync("/api/v1/auth/login", Json(loginReq));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var json = await response.Content.ReadAsStringAsync();
        json.Should().Contain("UNAUTHORIZED");
    }

    [Fact]
    public async Task Login_WithEmailAddress_ReturnsTokens()
    {
        var loginReq = new { usernameOrEmail = "employee@factorymms.local", password = "Employee123!" };
        var response = await _client.PostAsync("/api/v1/auth/login", Json(loginReq));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponseDto>>(_jsonOptions);
        result!.Success.Should().BeTrue();
        result.Data!.User.Roles.Should().Contain("EMPLOYEE");
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401()
    {
        var loginReq = new { usernameOrEmail = "Admin", password = "WrongPassword!" };
        var response = await _client.PostAsync("/api/v1/auth/login", Json(loginReq));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var json = await response.Content.ReadAsStringAsync();
        json.Should().Contain("UNAUTHORIZED");
    }

    [Fact]
    public async Task Login_WithNonExistentUser_Returns401()
    {
        var loginReq = new { usernameOrEmail = "nonexistent@test.com", password = "SomePassword123!" };
        var response = await _client.PostAsync("/api/v1/auth/login", Json(loginReq));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_WithEmptyCredentials_Returns400()
    {
        var loginReq = new { usernameOrEmail = "", password = "" };
        var response = await _client.PostAsync("/api/v1/auth/login", Json(loginReq));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var json = await response.Content.ReadAsStringAsync();
        json.Should().Contain("VALIDATION_ERROR");
    }

    [Fact]
    public async Task GetMe_WithValidToken_ReturnsCurrentUser()
    {
        // Login first
        var loginReq = new { usernameOrEmail = "checker", password = "Checker123!" };
        var loginResp = await _client.PostAsync("/api/v1/auth/login", Json(loginReq));
        var loginResult = await loginResp.Content.ReadFromJsonAsync<ApiResponse<LoginResponseDto>>(_jsonOptions);
        var token = loginResult!.Data!.AccessToken;

        // Call /me
        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        var meResp = await _client.GetAsync("/api/v1/auth/me");
        _client.DefaultRequestHeaders.Authorization = null;

        meResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var meResult = await meResp.Content.ReadFromJsonAsync<ApiResponse<UserDto>>(_jsonOptions);
        meResult!.Data!.Username.Should().Be("checker");
        meResult.Data.Roles.Should().Contain("CHECKER");
    }

    [Fact]
    public async Task GetMe_WithoutToken_Returns401()
    {
        var response = await _client.GetAsync("/api/v1/auth/me");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task RefreshToken_WithValidToken_ReturnsNewTokens()
    {
        // Login
        var loginReq = new { usernameOrEmail = "manager", password = "Manager123!" };
        var loginResp = await _client.PostAsync("/api/v1/auth/login", Json(loginReq));
        var loginResult = await loginResp.Content.ReadFromJsonAsync<ApiResponse<LoginResponseDto>>(_jsonOptions);
        var refreshToken = loginResult!.Data!.RefreshToken;

        // Refresh
        var refreshReq = new { refreshToken };
        var refreshResp = await _client.PostAsync("/api/v1/auth/refresh", Json(refreshReq));

        refreshResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var refreshResult = await refreshResp.Content.ReadFromJsonAsync<ApiResponse<LoginResponseDto>>(_jsonOptions);
        refreshResult!.Data!.AccessToken.Should().NotBeNullOrEmpty();
        refreshResult.Data.RefreshToken.Should().NotBeNullOrEmpty();
        refreshResult.Data.RefreshToken.Should().NotBe(refreshToken, "new refresh token should be issued on rotation");
    }

    [Fact]
    public async Task RefreshToken_WithInvalidToken_Returns401()
    {
        var refreshReq = new { refreshToken = "invalid-token-xyz" };
        var response = await _client.PostAsync("/api/v1/auth/refresh", Json(refreshReq));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // =========================================================
    // Authorization: each role has correct permissions
    // =========================================================
    [Theory]
    [InlineData("employee", "Employee123!", "EMPLOYEE", "request.create")]
    [InlineData("checker", "Checker123!", "CHECKER", "check.perform")]
    [InlineData("manager", "Manager123!", "MANAGER", "approval.decide")]
    [InlineData("gate", "Gate123!", "GATE_OPERATOR", "gate.confirm")]
    public async Task Login_EachRole_HasExpectedPermissions(
        string username, string password, string expectedRole, string expectedPermission)
    {
        var loginReq = new { usernameOrEmail = username, password };
        var response = await _client.PostAsync("/api/v1/auth/login", Json(loginReq));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponseDto>>(_jsonOptions);
        result!.Data!.User.Roles.Should().Contain(expectedRole);
        result.Data.User.Permissions.Should().Contain(expectedPermission);
    }

    // =========================================================
    // DB Smoke test: all entities queryable (column mismatch detection)
    // =========================================================
    [Fact]
    public async Task DbContext_CanQueryAllEntities_NoColumnMismatch()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FactoryMms.Infrastructure.Data.AppDbContext>();

        // Each of these will throw if there's a column mapping error
        var act = async () =>
        {
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.Users);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.Roles);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.Permissions);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.Materials);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.MaterialCategories);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.Units);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.Suppliers);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.Vehicles);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.Drivers);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.MaterialRequests);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.RequestItems);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.Inspections);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.ApprovalHistories);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.GateTransactions);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.InventoryTransactions);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.InventoryStocks);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.QrCodes);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.Notifications);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.AuditLogs);
            _ = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.RefreshTokens);
        };

        await act.Should().NotThrowAsync("all entity-to-table mappings should be valid");
    }
}

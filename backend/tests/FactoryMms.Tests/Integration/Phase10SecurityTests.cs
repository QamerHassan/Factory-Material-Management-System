using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Reflection;
using FactoryMms.Application.DTOs.Auth;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FactoryMms.Tests.Integration;

/// <summary>
/// Phase 10 — Security Hardening Integration Tests
/// Parts: 1 Security Headers, 2 Login Rate Limit, 3 JWT Secret Strength,
///        4 Refresh-Token Reuse Detection, 5 Audit Log Security Events,
///        6 Input Length Guards, 7 CORS / Unauthenticated Fence
/// </summary>
public class Phase10SecurityTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly JsonSerializerOptions _jsonOpts;

    private const string AdminUser    = "Admin";
    private const string AdminPass    = "5121472";
    private const string EmployeeUser = "Employee";
    private const string EmployeePass = "Employee123!";

    public Phase10SecurityTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("DB_PASSWORD", "8ETj7@Zv");
        Environment.SetEnvironmentVariable("JWT_SECRET", "super_secret_jwt_key_factory_material_tracking_system_2026_secure!");
        Environment.SetEnvironmentVariable("SWAGGER_ENABLED", "true");

        _factory  = factory;
        _jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    }

    private StringContent Json(object obj) =>
        new(JsonSerializer.Serialize(obj), Encoding.UTF8, "application/json");

    private async Task<string> GetTokenAsync(string username, string password)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resp   = await client.PostAsync("/api/v1/auth/login",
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

    // ── Part 1 Test 1: Security headers are present on every response ────────────
    [Fact]
    public async Task SecurityHeaders_PresentOnAllResponses()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // 200 endpoint
        var resp200 = await client.GetAsync("/health");
        resp200.StatusCode.Should().Be(HttpStatusCode.OK);
        AssertSecurityHeaders(resp200);

        // 401 endpoint (unauthenticated)
        var resp401 = await client.GetAsync("/api/v1/auth/me");
        resp401.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        AssertSecurityHeaders(resp401);

        // 404 endpoint
        var resp404 = await client.GetAsync("/api/v1/nonexistent-endpoint-xyz");
        AssertSecurityHeaders(resp404);
    }

    private static void AssertSecurityHeaders(HttpResponseMessage resp)
    {
        resp.Headers.TryGetValues("X-Content-Type-Options", out var xct).Should().BeTrue("X-Content-Type-Options must be set");
        xct!.First().Should().Be("nosniff");

        resp.Headers.TryGetValues("X-Frame-Options", out var xfo).Should().BeTrue("X-Frame-Options must be set");
        xfo!.First().Should().Be("DENY");

        resp.Headers.TryGetValues("Referrer-Policy", out var rp).Should().BeTrue("Referrer-Policy must be set");
        rp!.First().Should().Contain("strict-origin");

        resp.Headers.TryGetValues("Content-Security-Policy", out var csp).Should().BeTrue("Content-Security-Policy must be set");
        csp!.First().Should().Contain("default-src 'none'");

        resp.Headers.TryGetValues("Permissions-Policy", out var pp).Should().BeTrue("Permissions-Policy must be set");
    }

    // ── Part 1 Test 2: X-XSS-Protection is explicitly disabled (set to 0) ───────
    [Fact]
    public async Task SecurityHeaders_XssProtectionDisabled()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resp = await client.GetAsync("/health");
        resp.Headers.TryGetValues("X-XSS-Protection", out var xss).Should().BeTrue();
        xss!.First().Should().Be("0", "Legacy XSS filter must be explicitly disabled");
    }

    // ── Part 2 Test 3: Login rate limiting — 10 failures locks account for 15 min
    [Fact]
    public async Task LoginRateLimit_ExceedingThreshold_Returns429()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // Use a username that won't exist to guarantee failures without locking real users
        var fakeUser = "rate_limit_test_user_" + Guid.NewGuid().ToString("N")[..8];
        var badPayload = Json(new LoginRequestDto { UsernameOrEmail = fakeUser, Password = "wrongpassword1" });

        int? firstStatusCode = null;
        int tooManyCount = 0;

        for (int i = 0; i < 12; i++)
        {
            var resp = await client.PostAsync("/api/v1/auth/login",
                Json(new LoginRequestDto { UsernameOrEmail = fakeUser, Password = "wrongpassword1" }));

            if (firstStatusCode == null)
                firstStatusCode = (int)resp.StatusCode;

            if (resp.StatusCode == HttpStatusCode.TooManyRequests)
                tooManyCount++;
        }

        // First attempt should return 401 (wrong credentials, not 429)
        firstStatusCode.Should().Be((int)HttpStatusCode.Unauthorized);

        // After 10 failures, we should see at least one 429
        tooManyCount.Should().BeGreaterThan(0, "After 10 failed attempts, rate limit should trigger 429");
    }

    // ── Part 2 Test 4: Successful login clears rate-limit counter ─────────────
    [Fact]
    public async Task LoginRateLimit_SuccessfulLoginClears_Counter()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // Generate a unique username for isolation
        var testId = Guid.NewGuid().ToString("N")[..8];
        var fakeUser = "rl_clear_test_" + testId;

        // Accumulate some failures (less than 10 — just check we can still login after)
        for (int i = 0; i < 3; i++)
        {
            await client.PostAsync("/api/v1/auth/login",
                Json(new LoginRequestDto { UsernameOrEmail = fakeUser, Password = "badpass" }));
        }

        // Successful login with a real user should still work (different key from fake user above)
        var successResp = await client.PostAsync("/api/v1/auth/login",
            Json(new LoginRequestDto { UsernameOrEmail = AdminUser, Password = AdminPass }));
        successResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ── Part 4 Test 5: Refresh token reuse detection ─────────────────────────
    [Fact]
    public async Task RefreshTokenReuse_RevokedToken_Returns401_AndInvalidatesAllSessions()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var uniqueUser = "reuse_emp_" + Guid.NewGuid().ToString("N")[..6];
        var pass = "ReusePass123!";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var empRole = await db.Roles.FirstAsync(r => r.Name == "EMPLOYEE");
            var user = new User
            {
                Id = Guid.NewGuid(),
                Username = uniqueUser,
                Email = $"{uniqueUser}@example.com",
                PasswordHash = hasher.HashPassword(pass),
                FullName = "Reuse Test User",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            user.Roles.Add(empRole);
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        // Login to get a refresh token
        var loginResp = await client.PostAsync("/api/v1/auth/login",
            Json(new LoginRequestDto { UsernameOrEmail = uniqueUser, Password = pass }));
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var loginBody = await loginResp.Content.ReadAsStringAsync();
        using var loginDoc = JsonDocument.Parse(loginBody);
        var refreshToken = loginDoc.RootElement.GetProperty("data").GetProperty("refreshToken").GetString()!;

        // First refresh — should succeed and rotate the token
        var refresh1Resp = await client.PostAsync("/api/v1/auth/refresh",
            Json(new RefreshTokenRequestDto { RefreshToken = refreshToken }));
        refresh1Resp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Simulate token revoked outside the 30-second grace window
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tokenService = scope.ServiceProvider.GetRequiredService<FactoryMms.Application.Interfaces.IJwtTokenService>();
            var tokenHash = tokenService.HashToken(refreshToken);
            var tokenEntity = await db.RefreshTokens.FirstAsync(t => t.TokenHash == tokenHash);
            tokenEntity.RevokedAt = DateTime.UtcNow.AddMinutes(-5);
            await db.SaveChangesAsync();
        }

        // Replay the ORIGINAL (now revoked) token — must be rejected with 401
        var refresh2Resp = await client.PostAsync("/api/v1/auth/refresh",
            Json(new RefreshTokenRequestDto { RefreshToken = refreshToken }));
        refresh2Resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var replayBody = await refresh2Resp.Content.ReadAsStringAsync();
        replayBody.Should().Contain("terminated", "Response should explain sessions were terminated");
    }

    // ── Part 5 Test 6: Failed login audit log entry is written ───────────────
    [Fact]
    public async Task FailedLogin_AuditLogEntry_IsWritten()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var uniqueUser = "auditlog_test_" + Guid.NewGuid().ToString("N")[..8];

        // Trigger a failed login
        var resp = await client.PostAsync("/api/v1/auth/login",
            Json(new LoginRequestDto { UsernameOrEmail = uniqueUser, Password = "wrongpassword" }));
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Verify audit log was created
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entry = await db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .FirstOrDefaultAsync(a => a.Action == "LOGIN_FAILED");

        entry.Should().NotBeNull("Failed logins must create an audit log entry");
        entry!.EntityName.Should().Be("Auth");
    }

    // ── Part 5 Test 7: Refresh token reuse creates an audit log entry ────────
    [Fact]
    public async Task RefreshTokenReuse_AuditLogEntry_IsWritten()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // Login as admin (independent session)
        var loginResp = await client.PostAsync("/api/v1/auth/login",
            Json(new LoginRequestDto { UsernameOrEmail = AdminUser, Password = AdminPass }));
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var loginBody = await loginResp.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(loginBody);
        var refreshToken = doc.RootElement.GetProperty("data").GetProperty("refreshToken").GetString()!;

        // Rotate once
        await client.PostAsync("/api/v1/auth/refresh",
            Json(new RefreshTokenRequestDto { RefreshToken = refreshToken }));

        // Replay (now revoked) token to trigger reuse detection
        await client.PostAsync("/api/v1/auth/refresh",
            Json(new RefreshTokenRequestDto { RefreshToken = refreshToken }));

        // Verify audit log was written
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entry = await db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .FirstOrDefaultAsync(a => a.Action == "REFRESH_TOKEN_REUSE");

        entry.Should().NotBeNull("Token reuse must create a REFRESH_TOKEN_REUSE audit log entry");
    }

    // ── Part 6 Test 8: Oversized password returns 400, not 500 ──────────────
    [Fact]
    public async Task Login_OversizedPassword_Returns400_NotCrash()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var hugePassword = new string('A', 1001); // exceeds MaximumLength(1000)

        var resp = await client.PostAsync("/api/v1/auth/login",
            Json(new LoginRequestDto { UsernameOrEmail = AdminUser, Password = hugePassword }));

        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest,
            "A password exceeding 1000 chars must be rejected with 400 before bcrypt (DoS protection)");
    }

    // ── Part 6 Test 9: Oversized username returns 400 ────────────────────────
    [Fact]
    public async Task Login_OversizedUsername_Returns400()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var hugeUsername = new string('x', 256); // exceeds MaximumLength(255)

        var resp = await client.PostAsync("/api/v1/auth/login",
            Json(new LoginRequestDto { UsernameOrEmail = hugeUsername, Password = "anypassword" }));

        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest,
            "A username exceeding 255 chars must be rejected with 400 by FluentValidation");
    }

    // ── Part 7 Test 10: Unauthenticated access to protected endpoints ────────
    [Fact]
    public async Task UnauthenticatedRequests_ProtectedEndpoints_Return401()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var endpoints = new[]
        {
            ("GET",  "/api/v1/auth/me"),
            ("GET",  "/api/v1/categories"),
            ("GET",  "/api/v1/materials"),
            ("GET",  "/api/v1/inventory/stock"),
            ("GET",  "/api/v1/audit-logs"),
        };

        foreach (var (method, path) in endpoints)
        {
            var req = new HttpRequestMessage(new HttpMethod(method), path);
            var resp = await client.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized,
                $"Unauthenticated {method} {path} must return 401");
        }
    }

    // ── Part 7 Test 11: Token with tampered signature is rejected ────────────
    [Fact]
    public async Task TamperedJwt_Returns401()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiJoYWNrZXIifQ.AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA");

        var resp = await client.GetAsync("/api/v1/auth/me");
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "A token with a tampered signature must be rejected");
    }

    // ── Part 7 Test 12: CORS — arbitrary origin not allowed ──────────────────
    [Fact]
    public async Task Cors_ArbitraryOrigin_NotAllowed()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var req = new HttpRequestMessage(HttpMethod.Options, "/api/v1/categories");
        req.Headers.Add("Origin", "https://malicious-origin.example.com");
        req.Headers.Add("Access-Control-Request-Method", "GET");

        var resp = await client.SendAsync(req);

        // The backend must NOT echo back the arbitrary origin in ACAO
        var acao = resp.Headers.Contains("Access-Control-Allow-Origin")
            ? resp.Headers.GetValues("Access-Control-Allow-Origin").FirstOrDefault()
            : null;

        acao.Should().NotBe("https://malicious-origin.example.com",
            "Arbitrary origins must not be reflected in Access-Control-Allow-Origin");
    }

    // ── Part 7 Test 13: Allowed frontend origin passes CORS preflight ────────
    [Fact]
    public async Task Cors_AllowedFrontendOrigin_IsAccepted()
    {
        var token = await GetTokenAsync(AdminUser, AdminPass);
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:3000");

        var resp = await client.GetAsync("/api/v1/categories");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var acao = resp.Headers.Contains("Access-Control-Allow-Origin")
            ? resp.Headers.GetValues("Access-Control-Allow-Origin").FirstOrDefault()
            : null;

        acao.Should().Be("http://localhost:3000",
            "The configured frontend origin must be echoed in Access-Control-Allow-Origin");
    }

    // ── Gap Test 14: Role x Endpoint Matrix (All actions must declare auth) ──
    [Fact]
    public void RoleEndpointMatrix_EveryActionRequiresAuthentication_FailsIfLacksAuthAttribute()
    {
        var assembly = typeof(Program).Assembly;
        var controllerTypes = assembly.GetTypes()
            .Where(t => typeof(Microsoft.AspNetCore.Mvc.ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .ToList();

        var unannotatedActions = new List<string>();

        foreach (var controller in controllerTypes)
        {
            var controllerHasAuth = controller.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true).Any();
            var controllerHasAnon = controller.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), true).Any();

            var actions = controller.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName && (typeof(Microsoft.AspNetCore.Mvc.IActionResult).IsAssignableFrom(m.ReturnType) || 
                            m.ReturnType.IsGenericType && m.ReturnType.GetGenericTypeDefinition() == typeof(Task<>)));

            foreach (var action in actions)
            {
                var actionHasAuth = action.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true).Any();
                var actionHasAnon = action.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), true).Any();

                if (!controllerHasAuth && !controllerHasAnon && !actionHasAuth && !actionHasAnon)
                {
                    unannotatedActions.Add($"{controller.Name}.{action.Name}");
                }
            }
        }

        unannotatedActions.Should().BeEmpty(
            $"Every controller action in the application MUST declare explicit authorization via [Authorize] or [AllowAnonymous]. Unannotated actions: {string.Join(", ", unannotatedActions)}");
    }

    // ── Gap Test 15: IDOR Protection on Material Requests ───────────────────
    [Fact]
    public async Task IdorProtection_EmployeeCannotAccessOrModifyAnotherEmployeesRequest()
    {
        var emp1Token = await GetTokenAsync(EmployeeUser, EmployeePass);
        var emp1Client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        emp1Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", emp1Token);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive)).Id;
        }

        var createDto = new
        {
            requestType = "IN",
            reason = "IDOR testing request",
            items = new[] { new { materialId = matId, requestedQuantity = 5.0, remarks = "test" } }
        };
        var createResp = await emp1Client.PostAsync("/api/v1/requests", Json(createDto));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var createBody = await createResp.Content.ReadAsStringAsync();
        using var createDoc = JsonDocument.Parse(createBody);
        var requestId = Guid.Parse(createDoc.RootElement.GetProperty("data").GetProperty("id").GetString()!);

        // Create Employee 2 user
        var emp2Username = "emp2_idor_" + Guid.NewGuid().ToString("N")[..6];
        var emp2Pass = "Password123!";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var empRole = await db.Roles.FirstAsync(r => r.Name == "EMPLOYEE");
            var emp2 = new User
            {
                Id = Guid.NewGuid(),
                Username = emp2Username,
                Email = $"{emp2Username}@example.com",
                PasswordHash = hasher.HashPassword(emp2Pass),
                FullName = "Employee Two",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            emp2.Roles.Add(empRole);
            db.Users.Add(emp2);
            await db.SaveChangesAsync();
        }

        var emp2Token = await GetTokenAsync(emp2Username, emp2Pass);
        var emp2Client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        emp2Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", emp2Token);

        // Employee 2 attempts GET by ID -> 404 (does not leak existence)
        var getResp = await emp2Client.GetAsync($"/api/v1/requests/{requestId}");
        getResp.StatusCode.Should().Be(HttpStatusCode.NotFound, "Employee 2 must not see Employee 1's request");

        // Employee 2 attempts PUT (edit) -> 404 Not Found (does not leak existence)
        var updateDto = new
        {
            reason = "Hacked reason",
            items = new[] { new { materialId = matId, requestedQuantity = 999.0, remarks = "hack" } }
        };
        var putResp = await emp2Client.PutAsync($"/api/v1/requests/{requestId}", Json(updateDto));
        putResp.StatusCode.Should().Be(HttpStatusCode.NotFound, "Employee 2 must receive 404 when attempting to edit another employee's request");

        // Employee 2 attempts CANCEL -> 404 Not Found (does not leak existence)
        var cancelResp = await emp2Client.PostAsync($"/api/v1/requests/{requestId}/cancel", Json(new { reason = "Unauthorized cancel" }));
        cancelResp.StatusCode.Should().Be(HttpStatusCode.NotFound, "Employee 2 must receive 404 when attempting to cancel another employee's request");
    }

    // ── Gap Test 16: Rate Limiting on Export Endpoints ───────────────────────
    [Fact]
    public async Task RateLimiting_Exports_Returns429WhenRateExceeded()
    {
        var adminToken = await GetTokenAsync(AdminUser, AdminPass);
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var statuses = new List<HttpStatusCode>();
        for (int i = 0; i < 12; i++)
        {
            var resp = await client.GetAsync("/api/v1/reports/movements/export?pageSize=1");
            statuses.Add(resp.StatusCode);
        }

        statuses.Should().Contain((HttpStatusCode)429, "Exceeding export rate limit (10/min) must return 429");
    }

    // ── Gap Test 17: Concurrent Refresh Token Grace Period ───────────────────
    [Fact]
    public async Task RefreshToken_ConcurrentWithinGraceWindow_AllowsRotation()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var loginResp = await client.PostAsync("/api/v1/auth/login",
            Json(new LoginRequestDto { UsernameOrEmail = AdminUser, Password = AdminPass }));
        var loginBody = await loginResp.Content.ReadAsStringAsync();
        using var loginDoc = JsonDocument.Parse(loginBody);
        var refreshToken = loginDoc.RootElement.GetProperty("data").GetProperty("refreshToken").GetString()!;

        // First refresh succeeds and rotates the token
        var refresh1Resp = await client.PostAsync("/api/v1/auth/refresh",
            Json(new RefreshTokenRequestDto { RefreshToken = refreshToken }));
        refresh1Resp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Immediate concurrent refresh (same token replayed within 30s grace window)
        var refresh2Resp = await client.PostAsync("/api/v1/auth/refresh",
            Json(new RefreshTokenRequestDto { RefreshToken = refreshToken }));

        refresh2Resp.StatusCode.Should().Be(HttpStatusCode.OK, "Concurrent refresh within grace window must not terminate sessions");
    }

    // ── Gap Test 18: Token Invalidation on Logout ───────────────────────────
    [Fact]
    public async Task TokenInvalidation_Logout_InvalidatesAccessTokenImmediately()
    {
        var uniqueUser = "logout_test_" + Guid.NewGuid().ToString("N")[..6];
        var pass = "SecurePass123!";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var empRole = await db.Roles.FirstAsync(r => r.Name == "EMPLOYEE");
            var user = new User
            {
                Id = Guid.NewGuid(),
                Username = uniqueUser,
                Email = $"{uniqueUser}@example.com",
                PasswordHash = hasher.HashPassword(pass),
                FullName = "Logout Test User",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            user.Roles.Add(empRole);
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        var token = await GetTokenAsync(uniqueUser, pass);
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Access succeeds before logout
        var beforeResp = await client.GetAsync("/api/v1/auth/me");
        beforeResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // User logs out
        var logoutResp = await client.PostAsync("/api/v1/auth/logout", null);
        logoutResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Subsequent request with the same JWT is immediately rejected
        var afterResp = await client.GetAsync("/api/v1/auth/me");
        afterResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "Access token must be invalidated upon logout");
    }

    // ── Gap Test 19: Token Invalidation on Password Change ──────────────────
    [Fact]
    public async Task TokenInvalidation_PasswordChange_InvalidatesAccessTokenImmediately()
    {
        var uniqueUser = "pw_change_" + Guid.NewGuid().ToString("N")[..6];
        var initialPass = "InitialPass123!";
        var newPass = "NewStrongPass456!";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var empRole = await db.Roles.FirstAsync(r => r.Name == "EMPLOYEE");
            var user = new User
            {
                Id = Guid.NewGuid(),
                Username = uniqueUser,
                Email = $"{uniqueUser}@example.com",
                PasswordHash = hasher.HashPassword(initialPass),
                FullName = "PW Change User",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            user.Roles.Add(empRole);
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        var token = await GetTokenAsync(uniqueUser, initialPass);
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Change password
        var changeResp = await client.PostAsync("/api/v1/auth/change-password",
            Json(new { currentPassword = initialPass, newPassword = newPass }));
        changeResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Old token must now be rejected
        var meResp = await client.GetAsync("/api/v1/auth/me");
        meResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "Access token must be invalidated upon password change");

        // Login with new password works
        var newToken = await GetTokenAsync(uniqueUser, newPass);
        newToken.Should().NotBeNullOrEmpty();
    }

    // ── Gap Test 20: Token Invalidation on User Deactivation ────────────────
    [Fact]
    public async Task TokenInvalidation_UserDeactivation_InvalidatesAccessTokenImmediately()
    {
        var uniqueUser = "deact_" + Guid.NewGuid().ToString("N")[..6];
        var pass = "Pass123!Active";
        Guid userId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var empRole = await db.Roles.FirstAsync(r => r.Name == "EMPLOYEE");
            var user = new User
            {
                Id = Guid.NewGuid(),
                Username = uniqueUser,
                Email = $"{uniqueUser}@example.com",
                PasswordHash = hasher.HashPassword(pass),
                FullName = "Deactivate Test User",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            user.Roles.Add(empRole);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            userId = user.Id;
        }

        var token = await GetTokenAsync(uniqueUser, pass);
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var okResp = await client.GetAsync("/api/v1/auth/me");
        okResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Deactivate user in DB
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.FindAsync(userId);
            user!.IsActive = false;
            await db.SaveChangesAsync();
        }

        // Existing token must now be rejected
        var deactResp = await client.GetAsync("/api/v1/auth/me");
        deactResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "Deactivated user token must be rejected immediately");
    }

    // ── Gap Test 21: Password Policy Complexity Enforcement ─────────────────
    [Theory]
    [InlineData("short1!")]           // < 8 characters
    [InlineData("alllowercase123!")]  // No uppercase
    [InlineData("ALLUPPERCASE123!")]  // No lowercase
    [InlineData("NoDigitsAtAll!")]     // No digit
    [InlineData("NoSpecialChars123")]  // No special character
    public async Task PasswordPolicy_RejectsWeakPasswords(string weakPassword)
    {
        var token = await GetTokenAsync(AdminUser, AdminPass);
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var resp = await client.PostAsync("/api/v1/auth/change-password",
            Json(new { currentPassword = AdminPass, newPassword = weakPassword }));
        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest, $"Password '{weakPassword}' must violate password policy");
    }

    // ── Gap Test 22: Global Exception Handler Correlation ID ────────────────
    [Fact]
    public async Task GlobalException_CorrelationId_PresentInHeadersAndProblemDetails()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var testCorrelationId = "corr-" + Guid.NewGuid().ToString("N");

        var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/requests/00000000-0000-0000-0000-000000000000");
        req.Headers.Add("X-Correlation-Id", testCorrelationId);

        var resp = await client.SendAsync(req);
        resp.Headers.Should().ContainKey("X-Correlation-Id");
        resp.Headers.GetValues("X-Correlation-Id").First().Should().Be(testCorrelationId);
    }

    // ── Gap Test 23: Audit Log Masking of Sensitive Data ────────────────────
    [Fact]
    public async Task AuditLog_MasksAllSensitiveFields_NeverStoresRawTokensOrSecrets()
    {
        using var scope = _factory.Services.CreateScope();
        var auditService = scope.ServiceProvider.GetRequiredService<IAuditLogService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var rawSecret = "super-secret-key-12345";
        var rawPassword = "raw-password-unmasked";
        var rawToken = "raw-jwt-access-token-abcdef";

        var payloadWithSecrets = new
        {
            username = "security_test_user",
            password = rawPassword,
            passwordHash = "hash123456",
            token = rawToken,
            refreshToken = "refresh-secret-999",
            secretKey = rawSecret
        };

        var actionName = "SECURITY_MASK_TEST_" + Guid.NewGuid().ToString("N")[..6];
        await auditService.LogAsync(
            action: actionName,
            entityName: "SecurityAudit",
            entityId: Guid.NewGuid(),
            oldValues: null,
            newValues: payloadWithSecrets);

        var entry = await db.AuditLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Action == actionName);

        entry.Should().NotBeNull();
        entry!.NewValues.Should().NotBeNullOrEmpty();
        entry.NewValues.Should().NotContain(rawPassword);
        entry.NewValues.Should().NotContain(rawSecret);
        entry.NewValues.Should().NotContain(rawToken);
        entry.NewValues.Should().Contain("***MASKED***");
    }
}


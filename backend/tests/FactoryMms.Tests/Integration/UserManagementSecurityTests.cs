using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Auth;
using FactoryMms.Application.DTOs.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace FactoryMms.Tests.Integration;

public class UserManagementSecurityTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly JsonSerializerOptions _jsonOpts;

    private const string AdminUser    = "Admin";
    private const string AdminPass    = "5121472";
    private const string EmployeeUser = "Employee";
    private const string EmployeePass = "Employee123!";
    private const string CheckerUser  = "Checker";
    private const string CheckerPass  = "Checker123!";
    private const string ManagerUser  = "Manager";
    private const string ManagerPass  = "Manager123!";
    private const string GateUser     = "Gate";
    private const string GatePass     = "Gate123!";

    public UserManagementSecurityTests(WebApplicationFactory<Program> factory)
    {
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

    [Fact]
    public async Task CreateUser_Anonymous_ReturnsUnauthorized()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var payload = new CreateUserDto
        {
            Username = "anon_created",
            Email = "anon@test.local",
            Password = "SecurePassword123!",
            FullName = "Anon Provision",
            Role = "EMPLOYEE"
        };

        var response = await client.PostAsync("/api/v1/users", Json(payload));
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("employee", "Employee123!")]
    [InlineData("checker", "Checker123!")]
    [InlineData("manager", "Manager123!")]
    [InlineData("gate", "Gate123!")]
    public async Task CreateUser_NonAdminRoles_ReturnForbidden(string username, string password)
    {
        var token = await GetTokenAsync(username, password);
        var client = CreateAuthClient(token);

        var payload = new CreateUserDto
        {
            Username = $"user_by_{username}_{Guid.NewGuid():N}"[..20],
            Email = $"{username}_{Guid.NewGuid():N}@test.local",
            Password = "SecurePassword123!",
            FullName = "Test Provisioning",
            Role = "ADMIN" // attempting self-privilege escalation
        };

        var response = await client.PostAsync("/api/v1/users", Json(payload));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("SUPERADMIN")]
    [InlineData("ROOT")]
    [InlineData("SYSTEM")]
    [InlineData("SECURITY_AUDITOR")]
    public async Task CreateUser_AdminWithInvalidOrEscalatedRole_ReturnsBadRequest(string invalidRole)
    {
        var token = await GetTokenAsync(AdminUser, AdminPass);
        var client = CreateAuthClient(token);

        var payload = new CreateUserDto
        {
            Username = $"esc_{Guid.NewGuid():N}"[..15],
            Email = $"esc_{Guid.NewGuid():N}@test.local",
            Password = "SecurePassword123!",
            FullName = "Escalation Attempt",
            Role = invalidRole
        };

        var response = await client.PostAsync("/api/v1/users", Json(payload));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("short1!")]
    [InlineData("alllowercase123!")]
    [InlineData("ALLUPPERCASE123!")]
    [InlineData("NoDigitsAtAll!")]
    [InlineData("NoSpecialChars123")]
    public async Task CreateUser_AdminWithWeakPassword_ReturnsBadRequest(string weakPassword)
    {
        var token = await GetTokenAsync(AdminUser, AdminPass);
        var client = CreateAuthClient(token);

        var payload = new CreateUserDto
        {
            Username = $"weak_{Guid.NewGuid():N}"[..15],
            Email = $"weak_{Guid.NewGuid():N}@test.local",
            Password = weakPassword,
            FullName = "Weak Pass User",
            Role = "EMPLOYEE"
        };

        var response = await client.PostAsync("/api/v1/users", Json(payload));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateUser_AdminWithValidPayload_ReturnsCreated()
    {
        var token = await GetTokenAsync(AdminUser, AdminPass);
        var client = CreateAuthClient(token);

        var uniqueUser = $"emp_{Guid.NewGuid():N}"[..15];
        var payload = new CreateUserDto
        {
            Username = uniqueUser,
            Email = $"{uniqueUser}@factorymms.local",
            Password = "SecureEmployeePass123!",
            FullName = "Valid Employee",
            Role = "EMPLOYEE",
            Phone = "+1234567890"
        };

        var response = await client.PostAsync("/api/v1/users", Json(payload));
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<ApiResponse<UserDto>>(body, _jsonOpts);
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data!.Username.Should().Be(uniqueUser);
        result.Data.Roles.Should().Contain("EMPLOYEE");
    }
}

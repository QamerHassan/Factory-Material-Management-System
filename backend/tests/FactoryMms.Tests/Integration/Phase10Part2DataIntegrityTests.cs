using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Approvals;
using FactoryMms.Application.DTOs.Auth;
using FactoryMms.Application.DTOs.Checks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Gate;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FactoryMms.Tests.Integration;

/// <summary>
/// Part 2 — Data Integrity and Concurrency
/// 1. Status-transition matrix: every legal and every illegal transition.
/// 2. RowVersion optimistic-concurrency guard (submit, check, approve races).
/// 3. Referential-integrity guard (material cannot be deleted if referenced).
/// 4. RequestNo uniqueness under parallel load.
/// 5. StatusHistory row created per transition.
/// </summary>
public class Phase10Part2DataIntegrityTests : IClassFixture<WebApplicationFactory<Program>>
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
    private const string GateUser     = "gate";
    private const string GatePass     = "Gate123!";

    public Phase10Part2DataIntegrityTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("JWT_SECRET",  "super_secret_jwt_key_factory_material_tracking_system_2026_secure!");
        Environment.SetEnvironmentVariable("SWAGGER_ENABLED", "true");

        _factory  = factory;
        _jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────

    private StringContent Json(object obj) =>
        new(JsonSerializer.Serialize(obj), Encoding.UTF8, "application/json");

    private async Task<string> GetTokenAsync(string username, string password)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resp   = await client.PostAsync("/api/v1/auth/login",
            Json(new LoginRequestDto { UsernameOrEmail = username, Password = password }));
        resp.IsSuccessStatusCode.Should().BeTrue($"Login failed for {username}: {resp.StatusCode}");
        var body = await resp.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private HttpClient CreateAuthClient(string token)
    {
        var c = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    private async Task<T?> ParseAsync<T>(HttpResponseMessage resp) where T : class
    {
        var body = await resp.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<ApiResponse<T>>(body, _jsonOpts)?.Data;
    }

    private async Task<(Guid suppId, Guid vehId, Guid drvId, string vehNum, string drvName)> GetRequiredIdsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var supp = await db.Suppliers.FirstOrDefaultAsync(s => s.IsActive)
                   ?? throw new Exception("No active supplier found.");
        var veh  = await db.Vehicles.FirstOrDefaultAsync(v => v.IsActive)
                   ?? throw new Exception("No active vehicle found.");
        var drv  = await db.Drivers.FirstOrDefaultAsync(d => d.IsActive)
                   ?? throw new Exception("No active driver found.");

        return (supp.Id, veh.Id, drv.Id, veh.VehicleNumber, drv.Name);
    }

    private async Task<MaterialRequestDto> CreateDraftAsync(HttpClient client, Guid materialId, decimal quantity = 5m)
    {
        var (suppId, vehId, drvId, _, _) = await GetRequiredIdsAsync();
        var dto = new CreateRequestDto
        {
            RequestType = "IN",
            SupplierId  = suppId,
            VehicleId   = vehId,
            DriverId    = drvId,
            Reason      = "Data integrity test delivery",
            Items       = new List<RequestItemInputDto>
            {
                new() { MaterialId = materialId, RequestedQuantity = quantity, Remarks = "Test item" }
            }
        };
        var resp = await client.PostAsync("/api/v1/requests", Json(dto));
        resp.StatusCode.Should().Be(HttpStatusCode.Created);
        var req = await ParseAsync<MaterialRequestDto>(resp);
        req.Should().NotBeNull();
        return req!;
    }

    private async Task<HttpResponseMessage> SubmitAsync(HttpClient client, Guid id) =>
        await client.PostAsync($"/api/v1/requests/{id}/submit", null!);

    private async Task<HttpResponseMessage> SubmitCheckAsync(HttpClient client, MaterialRequestDto req, string result = "ACCEPTED", decimal? actualQty = null)
    {
        var dto = new SubmitInspectionDto
        {
            Result  = result,
            Remarks = "Inspection: " + result,
            Items   = new List<CheckItemInputDto>
            {
                new()
                {
                    RequestItemId  = req.Items[0].Id,
                    ActualQuantity = actualQty ?? req.Items[0].RequestedQuantity,
                    Remarks        = "Quantity inspected"
                }
            }
        };
        return await client.PostAsync($"/api/v1/checks/{req.Id}", Json(dto));
    }

    private async Task<HttpResponseMessage> SubmitApprovalAsync(HttpClient client, MaterialRequestDto req, string action = "APPROVED")
    {
        var dto = new SubmitApprovalDto
        {
            Action     = action,
            Remarks    = "Manager decision: " + action,
            RowVersion = req.RowVersion
        };
        return await client.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(dto));
    }

    private async Task<HttpResponseMessage> ConfirmGateAsync(HttpClient client, MaterialRequestDto req)
    {
        var (_, _, _, vehNum, drvName) = await GetRequiredIdsAsync();
        var dto = new ConfirmGateDto
        {
            RequestNo     = req.RequestNo,
            RowVersion    = req.RowVersion,
            ScanMethod    = "MANUAL",
            VehicleNumber = req.VehicleNumber ?? vehNum,
            DriverName    = req.DriverName ?? drvName,
            Remarks       = "Gate arrival confirmation",
            Items         = new List<ConfirmGateItemDto>
            {
                new()
                {
                    RequestItemId     = req.Items[0].Id,
                    ConfirmedQuantity = req.Items[0].ActualQuantity ?? req.Items[0].RequestedQuantity
                }
            }
        };
        return await client.PostAsync("/api/v1/gate/confirm", Json(dto));
    }

    private async Task<MaterialRequestDto> AdvanceToReadyForGateAsync()
    {
        var empToken  = await GetTokenAsync(EmployeeUser, EmployeePass);
        var chkToken  = await GetTokenAsync(CheckerUser, CheckerPass);
        var mgrToken  = await GetTokenAsync(ManagerUser, ManagerPass);
        var empClient = CreateAuthClient(empToken);
        var chkClient = CreateAuthClient(chkToken);
        var mgrClient = CreateAuthClient(mgrToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var req = await CreateDraftAsync(empClient, matId);
        var submitResp = await SubmitAsync(empClient, req.Id);
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        var checkResp = await SubmitCheckAsync(chkClient, req, "ACCEPTED");
        checkResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(checkResp))!;

        var appResp = await SubmitApprovalAsync(mgrClient, req, "APPROVED");
        appResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(appResp))!;

        return req;
    }

    // ════════════════════════════════════════════════════════════════════════
    // SECTION 1 – Status-Transition Matrix (legal transitions)
    // ════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task StatusTransition_Draft_To_PendingCheck_IsLegal()
    {
        var empToken = await GetTokenAsync(EmployeeUser, EmployeePass);
        var client   = CreateAuthClient(empToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var req = await CreateDraftAsync(client, matId);
        (await SubmitAsync(client, req.Id)).StatusCode.Should().Be(HttpStatusCode.OK,
            "DRAFT → PENDING_CHECK is a legal transition");

        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var updated = await db2.MaterialRequests.FindAsync(req.Id);
        updated!.Status.Should().Be(RequestStatus.PendingCheck);
    }

    [Fact]
    public async Task StatusTransition_PendingCheck_To_Checked_IsLegal()
    {
        var empToken  = await GetTokenAsync(EmployeeUser, EmployeePass);
        var chkToken  = await GetTokenAsync(CheckerUser, CheckerPass);
        var empClient = CreateAuthClient(empToken);
        var chkClient = CreateAuthClient(chkToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var req = await CreateDraftAsync(empClient, matId);
        var submitResp = await SubmitAsync(empClient, req.Id);
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        var checkResp = await SubmitCheckAsync(chkClient, req, "ACCEPTED");
        checkResp.StatusCode.Should().Be(HttpStatusCode.OK, "PENDING_CHECK inspection is a legal transition");

        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var updated = await db2.MaterialRequests.FindAsync(req.Id);
        updated!.Status.Should().BeOneOf(RequestStatus.Checked, RequestStatus.PendingApproval);
    }

    [Fact]
    public async Task StatusTransition_PendingCheck_To_RejectedCheck_IsLegal()
    {
        var empToken  = await GetTokenAsync(EmployeeUser, EmployeePass);
        var chkToken  = await GetTokenAsync(CheckerUser, CheckerPass);
        var empClient = CreateAuthClient(empToken);
        var chkClient = CreateAuthClient(chkToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var req = await CreateDraftAsync(empClient, matId);
        var submitResp = await SubmitAsync(empClient, req.Id);
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        var checkResp = await SubmitCheckAsync(chkClient, req, "REJECTED", 0m);
        checkResp.StatusCode.Should().Be(HttpStatusCode.OK, "PENDING_CHECK → REJECTED_CHECK is a legal transition");

        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var updated = await db2.MaterialRequests.FindAsync(req.Id);
        updated!.Status.Should().Be(RequestStatus.RejectedCheck);
    }

    [Fact]
    public async Task StatusTransition_PendingApproval_To_Approved_IsLegal()
    {
        var empToken  = await GetTokenAsync(EmployeeUser, EmployeePass);
        var chkToken  = await GetTokenAsync(CheckerUser, CheckerPass);
        var mgrToken  = await GetTokenAsync(ManagerUser, ManagerPass);
        var empClient = CreateAuthClient(empToken);
        var chkClient = CreateAuthClient(chkToken);
        var mgrClient = CreateAuthClient(mgrToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var req = await CreateDraftAsync(empClient, matId);
        var submitResp = await SubmitAsync(empClient, req.Id);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        var checkResp = await SubmitCheckAsync(chkClient, req, "ACCEPTED");
        req = (await ParseAsync<MaterialRequestDto>(checkResp))!;

        var appResp = await SubmitApprovalAsync(mgrClient, req, "APPROVED");
        appResp.StatusCode.Should().Be(HttpStatusCode.OK, "PENDING_APPROVAL → APPROVED is a legal transition");

        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var updated = await db2.MaterialRequests.FindAsync(req.Id);
        updated!.Status.Should().BeOneOf(RequestStatus.Approved, RequestStatus.ReadyForGate);
    }

    [Fact]
    public async Task StatusTransition_PendingApproval_To_RejectedApproval_IsLegal()
    {
        var empToken  = await GetTokenAsync(EmployeeUser, EmployeePass);
        var chkToken  = await GetTokenAsync(CheckerUser, CheckerPass);
        var mgrToken  = await GetTokenAsync(ManagerUser, ManagerPass);
        var empClient = CreateAuthClient(empToken);
        var chkClient = CreateAuthClient(chkToken);
        var mgrClient = CreateAuthClient(mgrToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var req = await CreateDraftAsync(empClient, matId);
        var submitResp = await SubmitAsync(empClient, req.Id);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        var checkResp = await SubmitCheckAsync(chkClient, req, "ACCEPTED");
        req = (await ParseAsync<MaterialRequestDto>(checkResp))!;

        var rejectResp = await SubmitApprovalAsync(mgrClient, req, "REJECTED");
        rejectResp.StatusCode.Should().Be(HttpStatusCode.OK, "PENDING_APPROVAL → REJECTED_APPROVAL is a legal transition");

        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var updated = await db2.MaterialRequests.FindAsync(req.Id);
        updated!.Status.Should().Be(RequestStatus.RejectedApproval);
    }

    [Fact]
    public async Task StatusTransition_ReadyForGate_To_Completed_IsLegal()
    {
        var req = await AdvanceToReadyForGateAsync();
        var gateToken  = await GetTokenAsync(GateUser, GatePass);
        var gateClient = CreateAuthClient(gateToken);

        var confirmResp = await ConfirmGateAsync(gateClient, req);
        confirmResp.StatusCode.Should().Be(HttpStatusCode.OK, "READY_FOR_GATE → COMPLETED is a legal transition");

        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db2.MaterialRequests.FindAsync(req.Id))!.Status.Should().Be(RequestStatus.Completed);
    }

    [Fact]
    public async Task StatusTransition_Draft_Can_BeCancelled()
    {
        var empToken = await GetTokenAsync(EmployeeUser, EmployeePass);
        var client   = CreateAuthClient(empToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var req = await CreateDraftAsync(client, matId);
        (await client.PostAsync($"/api/v1/requests/{req.Id}/cancel", Json(new CancelRequestDto { Reason = "Cancelled test" })))
            .StatusCode.Should().Be(HttpStatusCode.OK, "A DRAFT request can be cancelled");

        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db2.MaterialRequests.FindAsync(req.Id))!.Status.Should().Be(RequestStatus.Cancelled);
    }

    // ════════════════════════════════════════════════════════════════════════
    // SECTION 1 – Status-Transition Matrix (illegal transitions)
    // ════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task StatusTransition_Submit_NonDraft_Returns409()
    {
        var empToken = await GetTokenAsync(EmployeeUser, EmployeePass);
        var client   = CreateAuthClient(empToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var req = await CreateDraftAsync(client, matId);
        (await SubmitAsync(client, req.Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        // Second submit — already PENDING_CHECK
        (await SubmitAsync(client, req.Id)).StatusCode
            .Should().Be(HttpStatusCode.Conflict,
                "Submitting a non-DRAFT request must return 409 Conflict");
    }

    [Fact]
    public async Task StatusTransition_Check_NonPendingCheck_Returns404Or409()
    {
        var empToken  = await GetTokenAsync(EmployeeUser, EmployeePass);
        var chkToken  = await GetTokenAsync(CheckerUser, CheckerPass);
        var empClient = CreateAuthClient(empToken);
        var chkClient = CreateAuthClient(chkToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        // DRAFT – not submitted
        var req = await CreateDraftAsync(empClient, matId);

        var resp = await SubmitCheckAsync(chkClient, req, "ACCEPTED");
        var code = (int)resp.StatusCode;
        code.Should().BeOneOf(new[] { 404, 409 }, "Checking a DRAFT request must be rejected (404 or 409)");
    }

    [Fact]
    public async Task StatusTransition_Approve_NonPendingApproval_Returns404Or409()
    {
        var empToken  = await GetTokenAsync(EmployeeUser, EmployeePass);
        var mgrToken  = await GetTokenAsync(ManagerUser, ManagerPass);
        var empClient = CreateAuthClient(empToken);
        var mgrClient = CreateAuthClient(mgrToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var req = await CreateDraftAsync(empClient, matId);
        var submitResp = await SubmitAsync(empClient, req.Id);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        // Request is PENDING_CHECK — try to approve directly (skip checker step)
        var resp = await SubmitApprovalAsync(mgrClient, req, "APPROVED");
        var code = (int)resp.StatusCode;
        code.Should().BeOneOf(new[] { 404, 409 }, "Approving a PENDING_CHECK request must be rejected");
    }

    [Fact]
    public async Task StatusTransition_Cancel_Completed_Returns409()
    {
        var req        = await AdvanceToReadyForGateAsync();
        var gateToken  = await GetTokenAsync(GateUser, GatePass);
        var adminToken = await GetTokenAsync(AdminUser, AdminPass);
        var gateClient  = CreateAuthClient(gateToken);
        var adminClient = CreateAuthClient(adminToken);

        (await ConfirmGateAsync(gateClient, req)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await adminClient.PostAsync($"/api/v1/requests/{req.Id}/cancel", Json(new CancelRequestDto { Reason = "Illegal cancel" })))
            .StatusCode.Should().Be(HttpStatusCode.Conflict,
                "Cancelling a COMPLETED request must return 409 Conflict");
    }

    [Fact]
    public async Task StatusTransition_EditDraft_AfterSubmit_Returns409()
    {
        var empToken = await GetTokenAsync(EmployeeUser, EmployeePass);
        var client   = CreateAuthClient(empToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var req = await CreateDraftAsync(client, matId);
        (await SubmitAsync(client, req.Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        var (suppId, vehId, drvId, _, _) = await GetRequiredIdsAsync();
        var updateDto = new UpdateRequestDto
        {
            SupplierId = suppId,
            VehicleId  = vehId,
            DriverId   = drvId,
            Reason     = "Illegal edit after submit",
            Items      = new List<RequestItemInputDto>
            {
                new() { MaterialId = matId, RequestedQuantity = 99m, Remarks = "hack" }
            }
        };
        (await client.PutAsync($"/api/v1/requests/{req.Id}", Json(updateDto)))
            .StatusCode.Should().Be(HttpStatusCode.Conflict,
                "Editing a non-DRAFT request must return 409 Conflict");
    }

    // ════════════════════════════════════════════════════════════════════════
    // SECTION 2 – RowVersion / Optimistic Concurrency
    // ════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Concurrency_TwoSimultaneousSubmits_ExactlyOneSucceeds()
    {
        var empToken = await GetTokenAsync(EmployeeUser, EmployeePass);
        var c1 = CreateAuthClient(empToken);
        var c2 = CreateAuthClient(empToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var req     = await CreateDraftAsync(c1, matId);
        var results = await Task.WhenAll(SubmitAsync(c1, req.Id), SubmitAsync(c2, req.Id));
        var codes   = results.Select(r => (int)r.StatusCode).ToList();

        codes.Count(c => c == 200).Should().Be(1, "Exactly one submit must succeed");
        codes.Count(c => c == 409).Should().Be(1, "The losing submit must return 409");
    }

    [Fact]
    public async Task Concurrency_TwoSimultaneousCheckerDecisions_ExactlyOneSucceeds()
    {
        var empToken  = await GetTokenAsync(EmployeeUser, EmployeePass);
        var chkToken  = await GetTokenAsync(CheckerUser, CheckerPass);
        var empClient = CreateAuthClient(empToken);
        var c1 = CreateAuthClient(chkToken);
        var c2 = CreateAuthClient(chkToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var req = await CreateDraftAsync(empClient, matId);
        var submitResp = await SubmitAsync(empClient, req.Id);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        var results = await Task.WhenAll(
            SubmitCheckAsync(c1, req, "ACCEPTED"),
            SubmitCheckAsync(c2, req, "ACCEPTED"));
        var codes = results.Select(r => (int)r.StatusCode).ToList();

        codes.Count(c => c == 200).Should().Be(1, "Exactly one checker decision must succeed");
        codes.Count(c => c == 409).Should().Be(1, "The concurrent duplicate must return 409");
    }

    [Fact]
    public async Task Concurrency_TwoSimultaneousApprovals_ExactlyOneSucceeds()
    {
        var empToken  = await GetTokenAsync(EmployeeUser, EmployeePass);
        var chkToken  = await GetTokenAsync(CheckerUser, CheckerPass);
        var mgrToken  = await GetTokenAsync(ManagerUser, ManagerPass);
        var empClient = CreateAuthClient(empToken);
        var chkClient = CreateAuthClient(chkToken);
        var m1 = CreateAuthClient(mgrToken);
        var m2 = CreateAuthClient(mgrToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var req = await CreateDraftAsync(empClient, matId);
        var submitResp = await SubmitAsync(empClient, req.Id);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        var checkResp = await SubmitCheckAsync(chkClient, req, "ACCEPTED");
        req = (await ParseAsync<MaterialRequestDto>(checkResp))!;

        var results = await Task.WhenAll(
            SubmitApprovalAsync(m1, req, "APPROVED"),
            SubmitApprovalAsync(m2, req, "APPROVED"));
        var codes = results.Select(r => (int)r.StatusCode).ToList();

        codes.Count(c => c == 200).Should().Be(1, "Exactly one approval must succeed");
        codes.Count(c => c == 409).Should().Be(1, "The concurrent duplicate approval must return 409");
    }

    // ════════════════════════════════════════════════════════════════════════
    // SECTION 3 – Referential Integrity
    // ════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task ReferentialIntegrity_DeleteMaterial_WithExistingRequest_IsRejected()
    {
        var empToken  = await GetTokenAsync(EmployeeUser, EmployeePass);
        var empClient = CreateAuthClient(empToken);

        Guid catId, unitId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            catId  = (await db.MaterialCategories.FirstAsync()).Id;
            unitId = (await db.Units.FirstAsync()).Id;
        }

        // Create a distinct material directly in DB
        var uniqueCode = "RI_" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var mat = new Material
        {
            Id = Guid.NewGuid(),
            Name = "Ref Integrity Material " + uniqueCode,
            MaterialCode = uniqueCode,
            CategoryId = catId,
            UnitId = unitId,
            MinimumStock = 0,
            MaximumStock = 100,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Materials.Add(mat);
            await db.SaveChangesAsync();
        }

        // Create a draft referencing this material
        await CreateDraftAsync(empClient, mat.Id);

        // Attempting to delete the referenced material from DB must violate FK constraint
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var trackedMat = await db.Materials.FindAsync(mat.Id);
            trackedMat.Should().NotBeNull();
            db.Materials.Remove(trackedMat!);

            var act = () => db.SaveChangesAsync();
            await act.Should().ThrowAsync<DbUpdateException>(
                "Deleting a material referenced by a request item must violate the foreign key constraint");
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    // SECTION 4 – RequestNo uniqueness under parallel load
    // ════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task RequestNo_ParallelCreation_AllRequestsHaveUniqueNumbers()
    {
        var empToken = await GetTokenAsync(EmployeeUser, EmployeePass);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var (suppId, vehId, drvId, _, _) = await GetRequiredIdsAsync();
        var dto = new CreateRequestDto
        {
            RequestType = "IN",
            SupplierId  = suppId,
            VehicleId   = vehId,
            DriverId    = drvId,
            Reason      = "Parallel uniqueness test",
            Items       = new List<RequestItemInputDto>
            {
                new() { MaterialId = matId, RequestedQuantity = 1m, Remarks = "parallel" }
            }
        };

        var tasks = Enumerable.Range(0, 5).Select(async _ =>
        {
            var c = CreateAuthClient(empToken);
            var r = await c.PostAsync("/api/v1/requests", Json(dto));
            if (!r.IsSuccessStatusCode) return null as string;
            var req = await ParseAsync<MaterialRequestDto>(r);
            return req?.RequestNo;
        }).ToList();

        var numbers = (await Task.WhenAll(tasks)).Where(n => n != null).ToList();
        numbers.Count.Should().Be(5);
        numbers.Should().OnlyHaveUniqueItems("Each parallel request must receive a unique RequestNo");
    }

    // ════════════════════════════════════════════════════════════════════════
    // SECTION 5 – StatusHistory records every transition
    // ════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task StatusHistory_FullWorkflow_RecordsEveryTransition()
    {
        var empToken  = await GetTokenAsync(EmployeeUser, EmployeePass);
        var chkToken  = await GetTokenAsync(CheckerUser, CheckerPass);
        var mgrToken  = await GetTokenAsync(ManagerUser, ManagerPass);
        var gateToken = await GetTokenAsync(GateUser, GatePass);
        var empClient  = CreateAuthClient(empToken);
        var chkClient  = CreateAuthClient(chkToken);
        var mgrClient  = CreateAuthClient(mgrToken);
        var gateClient = CreateAuthClient(gateToken);

        Guid matId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            matId = (await db.Materials.FirstAsync(m => m.IsActive && !m.IsPerishable)).Id;
        }

        var req = await CreateDraftAsync(empClient, matId);
        var submitResp = await SubmitAsync(empClient, req.Id);
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        var checkResp = await SubmitCheckAsync(chkClient, req, "ACCEPTED");
        checkResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(checkResp))!;

        var approveResp = await SubmitApprovalAsync(mgrClient, req, "APPROVED");
        approveResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(approveResp))!;

        var confirmResp = await ConfirmGateAsync(gateClient, req);
        confirmResp.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var histories = await db2.RequestStatusHistories
            .AsNoTracking()
            .Where(h => h.RequestId == req.Id)
            .OrderBy(h => h.ChangedAt)
            .ToListAsync();

        histories.Should().NotBeEmpty("Status history must be recorded for every transition");
        histories.Count.Should().BeGreaterThanOrEqualTo(4,
            "History must record DRAFT→SUBMITTED, SUBMITTED→PENDING_CHECK, PENDING_CHECK→PENDING_APPROVAL, PENDING_APPROVAL→READY_FOR_GATE, READY_FOR_GATE→COMPLETED");
    }
}

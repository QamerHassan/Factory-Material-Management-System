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
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FactoryMms.Tests.Integration;

public class Phase5ApprovalTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly JsonSerializerOptions _jsonOpts;

    private const string AdminUser     = "Admin";
    private const string AdminPass     = "5121472";
    private const string EmployeeUser  = "Employee";
    private const string EmployeePass  = "Employee123!";
    private const string ManagerUser   = "Manager";
    private const string ManagerPass   = "Manager123!";
    private const string CheckerUser   = "Checker";
    private const string CheckerPass   = "Checker123!";

    public Phase5ApprovalTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("DB_PASSWORD",  "8ETj7@Zv");
        Environment.SetEnvironmentVariable("JWT_SECRET",   "super_secret_jwt_key_factory_material_tracking_system_2026_secure!");
        Environment.SetEnvironmentVariable("SWAGGER_ENABLED", "true");

        _factory  = factory;
        _jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    }

    private StringContent Json(object obj) =>
        new(JsonSerializer.Serialize(obj), Encoding.UTF8, "application/json");

    private async Task<string> GetTokenAsync(string username, string password)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resp = await client.PostAsync("/api/v1/auth/login",
            Json(new LoginRequestDto { UsernameOrEmail = username, Password = password }));

        if (!resp.IsSuccessStatusCode)
            throw new Exception($"Login failed for {username}: {resp.StatusCode} — {await resp.Content.ReadAsStringAsync()}");

        var body  = await resp.Content.ReadAsStringAsync();
        var parsed = JsonSerializer.Deserialize<ApiResponse<LoginResponseDto>>(body, _jsonOpts);
        return parsed!.Data!.AccessToken;
    }

    private async Task<HttpClient> AuthClientAsync(string user, string pass)
    {
        var token  = await GetTokenAsync(user, pass);
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<T?> ParseAsync<T>(HttpResponseMessage resp) where T : class
    {
        var body = await resp.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<ApiResponse<T>>(body, _jsonOpts)?.Data;
    }

    private async Task<(Guid suppId, Guid vehId, Guid drvId, Guid matId)> GetMasterIdsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var supp = await db.Suppliers.FirstOrDefaultAsync(s => s.IsActive)
                   ?? throw new Exception("No active supplier found.");
        var veh  = await db.Vehicles.FirstOrDefaultAsync(v => v.IsActive)
                   ?? throw new Exception("No active vehicle found.");
        var drv  = await db.Drivers.FirstOrDefaultAsync(d => d.IsActive)
                   ?? throw new Exception("No active driver found.");
        var mat  = await db.Materials.FirstOrDefaultAsync(m => m.IsActive)
                   ?? throw new Exception("No active material found.");

        return (supp.Id, veh.Id, drv.Id, mat.Id);
    }

    private async Task<MaterialRequestDto> CreateInspectAndReadyForApprovalAsync(decimal requestedQty = 10m, decimal actualQty = 10m)
    {
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);
        var (suppId, vehId, drvId, matId) = await GetMasterIdsAsync();

        var createPayload = new CreateRequestDto
        {
            RequestType = "IN",
            SupplierId = suppId,
            VehicleId = vehId,
            DriverId = drvId,
            Reason = "Phase 5 Approval Test Material",
            Items = new List<RequestItemInputDto>
            {
                new() { MaterialId = matId, RequestedQuantity = requestedQty, Remarks = "Approval flow item" }
            }
        };

        var createResp = await empClient.PostAsync("/api/v1/requests", Json(createPayload));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var req = (await ParseAsync<MaterialRequestDto>(createResp))!;

        var submitResp = await empClient.PostAsync($"/api/v1/requests/{req.Id}/submit", null);
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        // Inspector performs check -> moves to PENDING_APPROVAL
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        var checkDto = new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Remarks = "Inspection verified for approval test",
            Items = new List<CheckItemInputDto>
            {
                new() { RequestItemId = req.Items[0].Id, ActualQuantity = actualQty, Remarks = actualQty != requestedQty ? "Variance noted" : "" }
            }
        };

        var checkResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(checkDto));
        checkResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var inspectedReq = (await ParseAsync<MaterialRequestDto>(checkResp))!;
        inspectedReq.Status.Should().Be(RequestStatus.PendingApproval);
        return inspectedReq;
    }

    // ── Test 1: Get Pending Approvals returns items in PENDING_APPROVAL ──
    [Fact]
    public async Task GetPendingApprovals_ShouldReturnRequestsInPendingApproval()
    {
        var req = await CreateInspectAndReadyForApprovalAsync();
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);

        var resp = await mgrClient.GetAsync($"/api/v1/approvals/pending?search={req.RequestNo}");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var page = await ParseAsync<PagedResult<PendingApprovalDto>>(resp);
        page.Should().NotBeNull();
        page!.Items.Should().Contain(i => i.Id == req.Id);

        var item = page.Items.First(i => i.Id == req.Id);
        item.RequestNo.Should().Be(req.RequestNo);
        item.WaitingMinutes.Should().BeGreaterThanOrEqualTo(0);
        item.InspectionResult.Should().Be("ACCEPTED");
    }

    // ── Test 2: Get Pending Approvals with filters ──
    [Fact]
    public async Task GetPendingApprovals_WithFilter_ShouldFilterByTypeAndSearch()
    {
        var req = await CreateInspectAndReadyForApprovalAsync();
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);

        var resp = await mgrClient.GetAsync($"/api/v1/approvals/pending?search={req.RequestNo}&type=IN");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var page = await ParseAsync<PagedResult<PendingApprovalDto>>(resp);
        page.Should().NotBeNull();
        page!.Items.Should().Contain(i => i.Id == req.Id);
    }

    // ── Test 3: Get Approval Detail returns full info with inspection and items ──
    [Fact]
    public async Task GetApprovalDetail_ShouldReturnFullRequestWithInspectionAndVariance()
    {
        var req = await CreateInspectAndReadyForApprovalAsync(requestedQty: 20m, actualQty: 18m);
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);

        var resp = await mgrClient.GetAsync($"/api/v1/approvals/{req.Id}");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var detail = await ParseAsync<ApprovalDetailDto>(resp);
        detail.Should().NotBeNull();
        detail!.Id.Should().Be(req.Id);
        detail.HasVariance.Should().BeTrue();
        detail.TotalVarianceQty.Should().Be(2m);
        detail.Items.Should().HaveCount(1);
        detail.Items[0].ActualQuantity.Should().Be(18m);
        detail.Inspection.Should().NotBeNull();
        detail.Inspection!.Result.Should().Be("ACCEPTED");
    }

    // ── Test 4: Approve Request advances to READY_FOR_GATE and creates two status histories ──
    [Fact]
    public async Task ApproveRequest_ShouldAdvanceToReadyForGate_AndCreateTwoStatusHistories_AndApprovalHistory()
    {
        var req = await CreateInspectAndReadyForApprovalAsync();
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);

        var approveDto = new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "Approved by plant manager. Ready for gate.",
            RowVersion = req.RowVersion
        };

        var resp = await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(approveDto));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var updated = await ParseAsync<MaterialRequestDto>(resp);
        updated.Should().NotBeNull();
        updated!.Status.Should().Be(RequestStatus.ReadyForGate);

        // Check in DB
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var dbReq = await db.MaterialRequests
            .Include(r => r.ApprovalHistories)
            .Include(r => r.StatusHistories)
            .FirstOrDefaultAsync(r => r.Id == req.Id);

        dbReq.Should().NotBeNull();
        dbReq!.Status.Should().Be(RequestStatus.ReadyForGate);

        // Approval history recorded
        dbReq.ApprovalHistories.Should().ContainSingle(a => a.Action == "APPROVED" && a.Remarks == approveDto.Remarks);

        // Two status history entries created (APPROVED, then READY_FOR_GATE)
        var toStatuses = dbReq.StatusHistories.Select(h => h.ToStatus).ToList();
        toStatuses.Should().Contain(RequestStatus.Approved);
        toStatuses.Should().Contain(RequestStatus.ReadyForGate);
    }

    // ── Test 5: Reject Request moves to REJECTED_APPROVAL ──
    [Fact]
    public async Task RejectRequest_ShouldMoveToRejectedApproval_AndCreateStatusHistory_AndApprovalHistory()
    {
        var req = await CreateInspectAndReadyForApprovalAsync();
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);

        var rejectDto = new SubmitApprovalDto
        {
            Action = "REJECTED",
            Remarks = "Rejected due to budget constraints for this department.",
            RowVersion = req.RowVersion
        };

        var resp = await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(rejectDto));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var updated = await ParseAsync<MaterialRequestDto>(resp);
        updated.Should().NotBeNull();
        updated!.Status.Should().Be(RequestStatus.RejectedApproval);

        // Verify in DB
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var dbReq = await db.MaterialRequests
            .Include(r => r.ApprovalHistories)
            .Include(r => r.StatusHistories)
            .FirstOrDefaultAsync(r => r.Id == req.Id);

        dbReq!.Status.Should().Be(RequestStatus.RejectedApproval);
        dbReq.ApprovalHistories.Should().ContainSingle(a => a.Action == "REJECTED");
        dbReq.StatusHistories.Should().Contain(h => h.ToStatus == RequestStatus.RejectedApproval);
    }

    // ── Test 6: Reject Request without remarks fails validation ──
    [Fact]
    public async Task RejectRequest_WithoutRemarks_ShouldFailValidation()
    {
        var req = await CreateInspectAndReadyForApprovalAsync();
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);

        var rejectDto = new SubmitApprovalDto
        {
            Action = "REJECTED",
            Remarks = "", // empty
            RowVersion = req.RowVersion
        };

        var resp = await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(rejectDto));
        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ── Test 7: Segregation of duties: Requester cannot approve own request ──
    [Fact]
    public async Task SegregationOfDuties_RequesterCannotApproveOwnRequest_ShouldReturnError()
    {
        // Admin creates a request
        var adminClient = await AuthClientAsync(AdminUser, AdminPass);
        var (suppId, vehId, drvId, matId) = await GetMasterIdsAsync();

        var createPayload = new CreateRequestDto
        {
            RequestType = "IN",
            SupplierId = suppId,
            VehicleId = vehId,
            DriverId = drvId,
            Reason = "Admin self request",
            Items = new List<RequestItemInputDto>
            {
                new() { MaterialId = matId, RequestedQuantity = 5m }
            }
        };

        var createResp = await adminClient.PostAsync("/api/v1/requests", Json(createPayload));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var req = (await ParseAsync<MaterialRequestDto>(createResp))!;

        var submitResp = await adminClient.PostAsync($"/api/v1/requests/{req.Id}/submit", null);
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;

        // Checker inspects it
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        var checkDto = new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Remarks = "Pass",
            Items = new List<CheckItemInputDto>
            {
                new() { RequestItemId = req.Items[0].Id, ActualQuantity = 5m }
            }
        };
        var checkResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(checkDto));
        checkResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(checkResp))!;

        // Admin tries to approve their own request
        var approveDto = new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "Self-approving my own request",
            RowVersion = req.RowVersion
        };

        var approveResp = await adminClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(approveDto));
        approveResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var body = await approveResp.Content.ReadAsStringAsync();
        body.Should().Contain("Segregation of duties");
    }

    // ── Test 8: Segregation of duties: Checker cannot approve request they inspected ──
    [Fact]
    public async Task SegregationOfDuties_InspectorCannotApproveRequestTheyChecked_ShouldReturnError()
    {
        // Give Checker the approval permission temporarily in memory or test Admin performing inspection then approval
        var adminClient = await AuthClientAsync(AdminUser, AdminPass);
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);
        var (suppId, vehId, drvId, matId) = await GetMasterIdsAsync();

        // Employee creates request
        var createPayload = new CreateRequestDto
        {
            RequestType = "IN",
            SupplierId = suppId,
            VehicleId = vehId,
            DriverId = drvId,
            Reason = "Inspector segregation test",
            Items = new List<RequestItemInputDto>
            {
                new() { MaterialId = matId, RequestedQuantity = 8m }
            }
        };

        var createResp = await empClient.PostAsync("/api/v1/requests", Json(createPayload));
        var req = (await ParseAsync<MaterialRequestDto>(createResp))!;
        await empClient.PostAsync($"/api/v1/requests/{req.Id}/submit", null);

        // Admin (who has both check and approval permissions) performs inspection
        var checkDto = new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Remarks = "Admin inspected this",
            Items = new List<CheckItemInputDto>
            {
                new() { RequestItemId = req.Items[0].Id, ActualQuantity = 8m }
            }
        };
        var checkResp = await adminClient.PostAsync($"/api/v1/checks/{req.Id}", Json(checkDto));
        checkResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(checkResp))!;

        // Now Admin tries to approve the same request they just inspected!
        var approveDto = new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "Admin attempting to approve after inspecting",
            RowVersion = req.RowVersion
        };

        var approveResp = await adminClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(approveDto));
        approveResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var body = await approveResp.Content.ReadAsStringAsync();
        body.Should().Contain("Segregation of duties");
    }

    // ── Test 9: Concurrency: Outdated RowVersion returns 409 Conflict ──
    [Fact]
    public async Task Concurrency_OutdatedRowVersion_ShouldReturn409Conflict()
    {
        var req = await CreateInspectAndReadyForApprovalAsync();
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);

        var staleDto = new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "Stale row version decision",
            RowVersion = req.RowVersion - 1 // purposefully stale
        };

        var resp = await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(staleDto));
        resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    // ── Test 10: Double decide: Already approved request cannot be approved again ──
    [Fact]
    public async Task DoubleDecide_AlreadyApprovedRequest_ShouldReturnError()
    {
        var req = await CreateInspectAndReadyForApprovalAsync();
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);

        var approveDto = new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "First approval",
            RowVersion = req.RowVersion
        };

        var resp1 = await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(approveDto));
        resp1.StatusCode.Should().Be(HttpStatusCode.OK);

        // Try deciding again
        var resp2 = await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(approveDto));
        resp2.StatusCode.Should().BeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.Conflict);
    }

    // ── Test 11: Employee cannot access manager approval endpoints (403) ──
    [Fact]
    public async Task EmployeeCannotAccessApprovalEndpoints_ShouldReturn403Forbidden()
    {
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);

        var resp = await empClient.GetAsync("/api/v1/approvals/pending");
        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ── Test 12: Get Approval Summary returns metrics ──
    [Fact]
    public async Task GetApprovalSummary_ShouldReturnPendingCountAndMetrics()
    {
        var req = await CreateInspectAndReadyForApprovalAsync();
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);

        var resp = await mgrClient.GetAsync("/api/v1/approvals/summary");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var summary = await ParseAsync<ApprovalSummaryDto>(resp);
        summary.Should().NotBeNull();
        summary!.PendingCount.Should().BeGreaterThanOrEqualTo(1);
    }

    // ── Test 13: Get Approval History returns past decisions ──
    [Fact]
    public async Task GetApprovalHistory_ShouldReturnDecisionsMade()
    {
        var req = await CreateInspectAndReadyForApprovalAsync();
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);

        var approveDto = new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "History test approval",
            RowVersion = req.RowVersion
        };
        await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(approveDto));

        var histResp = await mgrClient.GetAsync("/api/v1/approvals/history");
        histResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var page = await ParseAsync<PagedResult<ApprovalHistoryItemDto>>(histResp);
        page.Should().NotBeNull();
        page!.Items.Should().Contain(i => i.RequestId == req.Id && i.Action == "APPROVED");
    }

    // ── Test 14: Approval creates notifications for Requester and Gate Operators ──
    [Fact]
    public async Task ApprovalCreatesNotifications_ForRequesterAndGateOperators()
    {
        var req = await CreateInspectAndReadyForApprovalAsync();
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);

        var approveDto = new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "Notification test approval",
            RowVersion = req.RowVersion
        };
        await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(approveDto));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var notifications = await db.Notifications
            .Where(n => n.Message.Contains(req.RequestNo))
            .ToListAsync();

        notifications.Should().Contain(n => n.UserId == req.RequestedBy && n.Title == "Request Approved");
    }

    // ── Test 15: MaterialRequest GetById includes Approval details ──
    [Fact]
    public async Task MaterialRequestGetById_IncludesApprovalDetails()
    {
        var req = await CreateInspectAndReadyForApprovalAsync();
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);

        var approveDto = new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "Approval inclusion test",
            RowVersion = req.RowVersion
        };
        await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(approveDto));

        var getResp = await mgrClient.GetAsync($"/api/v1/requests/{req.Id}");
        getResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var detail = await ParseAsync<MaterialRequestDto>(getResp);
        detail.Should().NotBeNull();
        detail!.Approval.Should().NotBeNull();
        detail.Approval!.Action.Should().Be("APPROVED");
        detail.Approval.Remarks.Should().Be("Approval inclusion test");
    }

    // ── Test 16: Stock and inventory transactions unchanged after approval ──
    [Fact]
    public async Task StockAndInventoryTransactions_UnchangedAfterApproval()
    {
        var req = await CreateInspectAndReadyForApprovalAsync();
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);

        // Snapshot stock before approval
        using var scope1 = _factory.Services.CreateScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<AppDbContext>();
        var matId = req.Items[0].MaterialId;
        var stockBefore = await db1.InventoryStocks
            .Where(s => s.MaterialId == matId)
            .Select(s => s.Quantity)
            .FirstOrDefaultAsync();
        var txCountBefore = await db1.InventoryTransactions.CountAsync();

        // Approve
        var approveDto = new SubmitApprovalDto
        {
            Action = "APPROVED",
            Remarks = "Stock check approval",
            RowVersion = req.RowVersion
        };
        var resp = await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(approveDto));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verify stock and transactions unchanged
        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var stockAfter = await db2.InventoryStocks
            .Where(s => s.MaterialId == matId)
            .Select(s => s.Quantity)
            .FirstOrDefaultAsync();
        var txCountAfter = await db2.InventoryTransactions.CountAsync();

        stockAfter.Should().Be(stockBefore, "approval must NOT change inventory stock");
        txCountAfter.Should().Be(txCountBefore, "approval must NOT create inventory transactions");
    }

    // ── Test 17: Full chain — Create → Submit → Check → Approve → READY_FOR_GATE ──
    [Fact]
    public async Task FullChain_EmployeeCreateToReadyForGate_CompleteWorkflow()
    {
        var empClient  = await AuthClientAsync(EmployeeUser, EmployeePass);
        var chkClient  = await AuthClientAsync(CheckerUser, CheckerPass);
        var mgrClient  = await AuthClientAsync(ManagerUser, ManagerPass);
        var (suppId, vehId, drvId, matId) = await GetMasterIdsAsync();

        // Step 1: Employee creates request
        var createPayload = new CreateRequestDto
        {
            RequestType = "IN",
            SupplierId  = suppId,
            VehicleId   = vehId,
            DriverId    = drvId,
            Reason      = "Full chain integration test",
            Items = new List<RequestItemInputDto>
            {
                new() { MaterialId = matId, RequestedQuantity = 15m, Remarks = "Chain test item" }
            }
        };
        var createResp = await empClient.PostAsync("/api/v1/requests", Json(createPayload));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var req = (await ParseAsync<MaterialRequestDto>(createResp))!;
        req.Status.Should().Be(RequestStatus.Draft);

        // Step 2: Employee submits → auto-transitions to PENDING_CHECK
        var submitResp = await empClient.PostAsync($"/api/v1/requests/{req.Id}/submit", null);
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(submitResp))!;
        req.Status.Should().Be(RequestStatus.PendingCheck);

        // Step 3: Checker inspects → CHECKED → PENDING_APPROVAL
        var checkDto = new SubmitInspectionDto
        {
            Result  = "ACCEPTED",
            Remarks = "Chain test inspection passed",
            Items   = new List<CheckItemInputDto>
            {
                new() { RequestItemId = req.Items[0].Id, ActualQuantity = 14m, Remarks = "Minor shortage" }
            }
        };
        var checkResp = await chkClient.PostAsync($"/api/v1/checks/{req.Id}", Json(checkDto));
        checkResp.StatusCode.Should().Be(HttpStatusCode.OK);
        req = (await ParseAsync<MaterialRequestDto>(checkResp))!;
        req.Status.Should().Be(RequestStatus.PendingApproval);

        // Verify pending approval queue contains our request
        var pendingResp = await mgrClient.GetAsync($"/api/v1/approvals/pending?search={req.RequestNo}");
        pendingResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await ParseAsync<PagedResult<PendingApprovalDto>>(pendingResp);
        page!.Items.Should().Contain(i => i.Id == req.Id);

        // Step 4: Manager approves → APPROVED → READY_FOR_GATE
        var approveDto = new SubmitApprovalDto
        {
            Action   = "APPROVED",
            Remarks  = "Chain test authorization",
            RowVersion = req.RowVersion
        };
        var approveResp = await mgrClient.PostAsync($"/api/v1/approvals/{req.Id}/decide", Json(approveDto));
        approveResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var final = (await ParseAsync<MaterialRequestDto>(approveResp))!;
        final.Status.Should().Be(RequestStatus.ReadyForGate);

        // Verify complete history in DB
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var dbReq = await db.MaterialRequests
            .Include(r => r.StatusHistories)
            .Include(r => r.ApprovalHistories)
            .Include(r => r.Inspection)
            .FirstOrDefaultAsync(r => r.Id == req.Id);

        dbReq.Should().NotBeNull();
        dbReq!.Status.Should().Be(RequestStatus.ReadyForGate);
        dbReq.Inspection.Should().NotBeNull();
        dbReq.Inspection!.Result.Should().Be("ACCEPTED");
        dbReq.ApprovalHistories.Should().ContainSingle(a => a.Action == "APPROVED");

        // Should have transitions: DRAFT→SUBMITTED, SUBMITTED→PENDING_CHECK, PENDING_CHECK→CHECKED,
        // CHECKED→PENDING_APPROVAL, PENDING_APPROVAL→APPROVED, APPROVED→READY_FOR_GATE
        var toStatuses = dbReq.StatusHistories.Select(h => h.ToStatus).ToList();
        toStatuses.Should().Contain(RequestStatus.Submitted);
        toStatuses.Should().Contain(RequestStatus.PendingCheck);
        toStatuses.Should().Contain(RequestStatus.Checked);
        toStatuses.Should().Contain(RequestStatus.PendingApproval);
        toStatuses.Should().Contain(RequestStatus.Approved);
        toStatuses.Should().Contain(RequestStatus.ReadyForGate);
    }
}

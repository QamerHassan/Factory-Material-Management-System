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

public class Phase4CheckTests : IClassFixture<WebApplicationFactory<Program>>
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

    public Phase4CheckTests(WebApplicationFactory<Program> factory)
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

    private async Task<MaterialRequestDto> CreateAndSubmitRequestAsync(string type = "IN")
    {
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);
        var (suppId, vehId, drvId, matId) = await GetMasterIdsAsync();

        var createPayload = new CreateRequestDto
        {
            RequestType = type,
            SupplierId = type == "IN" ? suppId : null,
            Destination = type == "OUT" ? "Warehouse B" : null,
            VehicleId = vehId,
            DriverId = drvId,
            Reason = "Phase 4 inspection testing",
            Items = new List<RequestItemInputDto>
            {
                new() { MaterialId = matId, RequestedQuantity = 10m, Remarks = "Test batch" }
            }
        };

        var createResp = await empClient.PostAsync("/api/v1/requests", Json(createPayload));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var req = (await ParseAsync<MaterialRequestDto>(createResp))!;

        var submitResp = await empClient.PostAsync($"/api/v1/requests/{req.Id}/submit", null);
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await ParseAsync<MaterialRequestDto>(submitResp))!;
    }

    // ── Test 1: Accept Inspection Moves to PENDING_APPROVAL and Records Everything ──
    [Fact]
    public async Task AcceptInspection_ShouldMoveToPendingApproval_AndRecordInspectionAndHistory()
    {
        var req = await CreateAndSubmitRequestAsync();
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);

        var submitDto = new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Remarks = "All goods in good physical condition.",
            Items = new List<CheckItemInputDto>
            {
                new() { RequestItemId = req.Items[0].Id, ActualQuantity = 10m, Remarks = "Full quantity received" }
            }
        };

        var resp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(submitDto));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var resultDto = await ParseAsync<MaterialRequestDto>(resp);
        resultDto.Should().NotBeNull();
        resultDto!.Status.Should().Be(RequestStatus.PendingApproval);
        resultDto.Items[0].ActualQuantity.Should().Be(10m);
        resultDto.Inspection.Should().NotBeNull();
        resultDto.Inspection!.Result.Should().Be("ACCEPTED");
        resultDto.Inspection.Remarks.Should().Be("All goods in good physical condition.");

        // Verify DB records
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var dbInspection = await db.Inspections.FirstOrDefaultAsync(i => i.RequestId == req.Id);
        dbInspection.Should().NotBeNull();
        dbInspection!.Result.Should().Be("ACCEPTED");

        var dbHistory = await db.RequestStatusHistories
            .Where(h => h.RequestId == req.Id)
            .OrderBy(h => h.ChangedAt)
            .ToListAsync();

        dbHistory.Select(h => h.ToStatus).Should().Contain(new[] { RequestStatus.Checked, RequestStatus.PendingApproval });

        // Verify notifications
        var notifications = await db.Notifications.Where(n => n.CreatedAt >= req.CreatedAt).ToListAsync();
        notifications.Should().Contain(n => n.NotificationType == "REQUEST_APPROVAL");
        notifications.Should().Contain(n => n.UserId == req.RequestedBy && n.Message.Contains("passed the physical check"));

        // Verify audit log
        var audits = await db.AuditLogs.Where(a => a.EntityId == req.Id).ToListAsync();
        audits.Should().Contain(a => a.Action == "CHECK_ACCEPT");
    }

    // ── Test 2: Reject Inspection Requires Remarks and Moves to REJECTED_CHECK ──
    [Fact]
    public async Task RejectInspection_ShouldRequireRemarks_AndMoveToRejectedCheck()
    {
        var req = await CreateAndSubmitRequestAsync();
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);

        // Reject without remarks -> 400
        var invalidDto = new SubmitInspectionDto
        {
            Result = "REJECTED",
            Remarks = ""
        };
        var badResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(invalidDto));
        badResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Reject with valid remarks -> OK
        var validDto = new SubmitInspectionDto
        {
            Result = "REJECTED",
            Remarks = "Damaged during transport, broken seals.",
            Items = new List<CheckItemInputDto>
            {
                new() { RequestItemId = req.Items[0].Id, ActualQuantity = 0m, Remarks = "Rejected batch" }
            }
        };
        var okResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(validDto));
        okResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var resultDto = await ParseAsync<MaterialRequestDto>(okResp);
        resultDto!.Status.Should().Be(RequestStatus.RejectedCheck);
        resultDto.Inspection.Should().NotBeNull();
        resultDto.Inspection!.Result.Should().Be("REJECTED");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var notify = await db.Notifications.FirstOrDefaultAsync(n => n.UserId == req.RequestedBy && n.Message.Contains("rejected"));
        notify.Should().NotBeNull();
    }

    // ── Test 3: Checking non-PENDING_CHECK Request Returns 409 ──
    [Fact]
    public async Task Check_NotPendingCheck_Returns409()
    {
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);
        var (suppId, vehId, drvId, matId) = await GetMasterIdsAsync();

        // Create draft (not submitted)
        var createResp = await empClient.PostAsync("/api/v1/requests", Json(new CreateRequestDto
        {
            RequestType = "IN",
            SupplierId = suppId,
            VehicleId = vehId,
            DriverId = drvId,
            Reason = "Draft testing",
            Items = new List<RequestItemInputDto> { new() { MaterialId = matId, RequestedQuantity = 5m } }
        }));
        var draft = (await ParseAsync<MaterialRequestDto>(createResp))!;

        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        var checkResp = await checkerClient.PostAsync($"/api/v1/checks/{draft.Id}", Json(new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Items = new List<CheckItemInputDto> { new() { RequestItemId = draft.Items[0].Id, ActualQuantity = 5m } }
        }));

        checkResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    // ── Test 4: Double Submit Inspection Returns 409 ──
    [Fact]
    public async Task DoubleSubmit_Returns409()
    {
        var req = await CreateAndSubmitRequestAsync();
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);

        var dto = new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Items = new List<CheckItemInputDto> { new() { RequestItemId = req.Items[0].Id, ActualQuantity = 10m } }
        };

        var firstResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(dto));
        firstResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var secondResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(dto));
        secondResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    // ── Test 5: Segregation of Duties: Creator Cannot Inspect Own Request ──
    [Fact]
    public async Task SegregationOfDuties_CheckerCannotInspectOwnRequest()
    {
        // Admin has both request.create and check.perform
        var adminClient = await AuthClientAsync(AdminUser, AdminPass);
        var (suppId, vehId, drvId, matId) = await GetMasterIdsAsync();

        var createResp = await adminClient.PostAsync("/api/v1/requests", Json(new CreateRequestDto
        {
            RequestType = "IN",
            SupplierId = suppId,
            VehicleId = vehId,
            DriverId = drvId,
            Reason = "Admin self request",
            Items = new List<RequestItemInputDto> { new() { MaterialId = matId, RequestedQuantity = 4m } }
        }));
        var req = (await ParseAsync<MaterialRequestDto>(createResp))!;
        await adminClient.PostAsync($"/api/v1/requests/{req.Id}/submit", null);

        // Admin attempts to inspect own request
        var checkResp = await adminClient.PostAsync($"/api/v1/checks/{req.Id}", Json(new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Items = new List<CheckItemInputDto> { new() { RequestItemId = req.Items[0].Id, ActualQuantity = 4m } }
        }));

        checkResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var body = await checkResp.Content.ReadAsStringAsync();
        body.Should().Contain("Segregation of duties");
    }

    // ── Test 6: Missing or Extra Items Returns 400 ──
    [Fact]
    public async Task Validation_MissingOrExtraItems_Returns400()
    {
        var req = await CreateAndSubmitRequestAsync();
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);

        // Missing items
        var missingResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Items = new List<CheckItemInputDto>()
        }));
        missingResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Foreign item id
        var foreignResp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Items = new List<CheckItemInputDto> { new() { RequestItemId = Guid.NewGuid(), ActualQuantity = 5m } }
        }));
        foreignResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ── Test 7: Actual Quantity Exceeding Requested Returns 400 ──
    [Fact]
    public async Task Validation_ActualAboveRequested_Returns400()
    {
        var req = await CreateAndSubmitRequestAsync();
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);

        var dto = new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Items = new List<CheckItemInputDto>
            {
                new() { RequestItemId = req.Items[0].Id, ActualQuantity = 999m } // Requested was 10
            }
        };

        var resp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(dto));
        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await resp.Content.ReadAsStringAsync();
        body.Should().Contain("cannot exceed requested quantity");
    }

    // ── Test 8: Accept with All Zero Quantities Returns 400 ──
    [Fact]
    public async Task Validation_AcceptAllZero_Returns400()
    {
        var req = await CreateAndSubmitRequestAsync();
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);

        var dto = new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Items = new List<CheckItemInputDto>
            {
                new() { RequestItemId = req.Items[0].Id, ActualQuantity = 0m }
            }
        };

        var resp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(dto));
        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await resp.Content.ReadAsStringAsync();
        body.Should().Contain("greater than zero");
    }

    // ── Test 9: Stock and Inventory Transactions Are Completely Unchanged ──
    [Fact]
    public async Task StockAndTransactions_UnchangedAfterCheck()
    {
        var req = await CreateAndSubmitRequestAsync();
        var matId = req.Items[0].MaterialId;

        using var scope1 = _factory.Services.CreateScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<AppDbContext>();
        var stockBefore = (await db1.InventoryStocks.FirstOrDefaultAsync(s => s.MaterialId == matId))?.Quantity ?? 0m;
        var txCountBefore = await db1.InventoryTransactions.CountAsync();

        // Perform physical check
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        var resp = await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Items = new List<CheckItemInputDto>
            {
                new() { RequestItemId = req.Items[0].Id, ActualQuantity = 10m }
            }
        }));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var stockAfter = (await db2.InventoryStocks.FirstOrDefaultAsync(s => s.MaterialId == matId))?.Quantity ?? 0m;
        var txCountAfter = await db2.InventoryTransactions.CountAsync();

        stockAfter.Should().Be(stockBefore, "Phase 4 physical check MUST NOT modify inventory stock.");
        txCountAfter.Should().Be(txCountBefore, "Phase 4 physical check MUST NOT insert inventory transactions.");
    }

    // ── Test 10: Role Guards: Unauthorized Users Forbidden, Checker Cannot Call /requests ──
    [Fact]
    public async Task RoleGuards_EnforcedOnCheckAndRequestEndpoints()
    {
        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);
        var mgrClient = await AuthClientAsync(ManagerUser, ManagerPass);
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        var anonClient = _factory.CreateClient();

        // Employee cannot view pending checks
        var empResp = await empClient.GetAsync("/api/v1/checks/pending");
        empResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Manager cannot view pending checks
        var mgrResp = await mgrClient.GetAsync("/api/v1/checks/pending");
        mgrResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Anonymous cannot access checks
        var anonResp = await anonClient.GetAsync("/api/v1/checks/pending");
        anonResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // CHECKER cannot call GET /api/v1/requests
        var checkerReqResp = await checkerClient.GetAsync("/api/v1/requests");
        checkerReqResp.StatusCode.Should().Be(HttpStatusCode.Forbidden, "Checker must access requests only via /checks/*");
    }

    // ── Test 11: Request Detail Exposes Inspection & Item Variance ──
    [Fact]
    public async Task RequestDetail_ExposesInspectionData_ToOwnerAndManager()
    {
        var req = await CreateAndSubmitRequestAsync();
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);

        await checkerClient.PostAsync($"/api/v1/checks/{req.Id}", Json(new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Remarks = "Good order",
            Items = new List<CheckItemInputDto>
            {
                new() { RequestItemId = req.Items[0].Id, ActualQuantity = 8m, Remarks = "2 items damaged in transit" }
            }
        }));

        var empClient = await AuthClientAsync(EmployeeUser, EmployeePass);
        var detailResp = await empClient.GetAsync($"/api/v1/requests/{req.Id}");
        detailResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var detail = await ParseAsync<MaterialRequestDto>(detailResp);
        detail!.Inspection.Should().NotBeNull();
        detail.Inspection!.Result.Should().Be("ACCEPTED");
        detail.Items[0].ActualQuantity.Should().Be(8m);
        detail.Items[0].VarianceQuantity.Should().Be(-2m);
        detail.Items[0].VariancePercent.Should().Be(-20m);
    }

    // ── Test 12: Check Summary Returns Valid Metrics ──
    [Fact]
    public async Task CheckSummary_ReturnsValidMetrics()
    {
        var checkerClient = await AuthClientAsync(CheckerUser, CheckerPass);
        var resp = await checkerClient.GetAsync("/api/v1/checks/summary");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var summary = await ParseAsync<CheckSummaryDto>(resp);
        summary.Should().NotBeNull();
        summary!.PendingNow.Should().BeGreaterThanOrEqualTo(0);
        summary.AverageWaitingTime.Should().NotBeNullOrEmpty();
    }

    // ── Test 13: Concurrency: Two Simultaneous Checks -> Exactly One Succeeds ──
    [Fact]
    public async Task Concurrency_TwoSimultaneousChecks_OneSucceeds_OneReturns409()
    {
        var req = await CreateAndSubmitRequestAsync();
        var checkerClient1 = await AuthClientAsync(CheckerUser, CheckerPass);
        var checkerClient2 = await AuthClientAsync(CheckerUser, CheckerPass);

        var dto = new SubmitInspectionDto
        {
            Result = "ACCEPTED",
            Remarks = "Concurrent check testing",
            Items = new List<CheckItemInputDto>
            {
                new() { RequestItemId = req.Items[0].Id, ActualQuantity = 10m }
            }
        };

        var task1 = checkerClient1.PostAsync($"/api/v1/checks/{req.Id}", Json(dto));
        var task2 = checkerClient2.PostAsync($"/api/v1/checks/{req.Id}", Json(dto));

        var responses = await Task.WhenAll(task1, task2);
        var statusCodes = responses.Select(r => r.StatusCode).ToList();

        statusCodes.Should().Contain(HttpStatusCode.OK);
        statusCodes.Should().Contain(HttpStatusCode.Conflict);
    }
}

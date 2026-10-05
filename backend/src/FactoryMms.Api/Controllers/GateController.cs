using System;
using System.Security.Claims;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Gate;
using FactoryMms.Application.Interfaces;
using FactoryMms.Infrastructure.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FactoryMms.Api.Controllers;

/// <summary>
/// Gate operator workflow for material movement and verification.
/// Requires 'gate.confirm' permission (GATE_OPERATOR and ADMIN).
/// </summary>
[ApiController]
[Route("api/v1/[controller]")]
[Authorize(Policy = "CanConfirmGate")]
public class GateController : ControllerBase
{
    private readonly IGateWorkflowService _gateWorkflow;
    private readonly IValidator<ConfirmGateDto> _confirmValidator;
    private readonly IGateLookupRateLimiter _rateLimiter;

    public GateController(
        IGateWorkflowService gateWorkflow,
        IValidator<ConfirmGateDto> confirmValidator,
        IGateLookupRateLimiter rateLimiter)
    {
        _gateWorkflow = gateWorkflow;
        _confirmValidator = confirmValidator;
        _rateLimiter = rateLimiter;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsAdmin => User.IsInRole("ADMIN");
    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>
    /// Look up request details by request number for QR scan or manual entry.
    /// Normalizes input (trim, uppercase).
    /// Returns 404 if request number is not found.
    /// Returns full details with items only when status is READY_FOR_GATE or COMPLETED.
    /// </summary>
    /// <param name="requestNo">The request number (e.g., REQ-IN-000001 or REQ-OUT-000002).</param>
    /// <response code="200">Lookup details returned.</response>
    /// <response code="404">Request number not found.</response>
    /// <response code="429">Too many lookup requests (rate limit exceeded).</response>
    [HttpGet("lookup/{requestNo}")]
    [ProducesResponseType(typeof(ApiResponse<GateLookupResponseDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 429)]
    public async Task<IActionResult> Lookup([FromRoute] string requestNo)
    {
        // Rate limiting per user / IP to prevent request number enumeration
        var rateKey = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ClientIp ?? "anon";
        _rateLimiter.CheckRateLimit(rateKey);

        var result = await _gateWorkflow.LookupByRequestNoAsync(requestNo);
        return Ok(ApiResponse<GateLookupResponseDto>.Ok(result));
    }

    /// <summary>
    /// Confirm material arrival (IN) or dispatch (OUT) at the factory gate.
    /// This is the ONLY operation in the system that adjusts stock balances.
    /// Atomic execution: executes in a single database transaction.
    /// </summary>
    /// <param name="dto">Confirmation payload with item quantities, vehicle, and driver.</param>
    /// <response code="200">Request confirmed and completed. Stock moved successfully.</response>
    /// <response code="400">Validation error or invalid item quantities.</response>
    /// <response code="403">Forbidden: segregation of duties or insufficient permissions.</response>
    /// <response code="404">Request not found.</response>
    /// <response code="409">Conflict: invalid state, rowVersion mismatch, or insufficient stock.</response>
    [HttpPost("confirm")]
    [ProducesResponseType(typeof(ApiResponse<ConfirmGateResultDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Confirm([FromBody] ConfirmGateDto dto)
    {
        var validation = await _confirmValidator.ValidateAsync(dto);
        if (!validation.IsValid)
            throw new ValidationException(validation.Errors);

        var result = await _gateWorkflow.ConfirmAsync(dto, CurrentUserId, ClientIp);
        return Ok(ApiResponse<ConfirmGateResultDto>.Ok(result, "Gate movement confirmed and inventory updated successfully."));
    }

    /// <summary>
    /// Paginated queue of requests currently in READY_FOR_GATE status.
    /// Sorted by oldest approved first.
    /// </summary>
    /// <param name="filter">Queue filters (request type, search term, pagination).</param>
    /// <response code="200">List of ready requests returned.</response>
    [HttpGet("ready")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<GateReadyItemDto>>), 200)]
    public async Task<IActionResult> GetReadyQueue([FromQuery] GateReadyFilterParams filter)
    {
        var result = await _gateWorkflow.GetReadyQueueAsync(filter);
        return Ok(ApiResponse<PagedResult<GateReadyItemDto>>.Ok(result));
    }

    /// <summary>
    /// Gate movement history. Shows transactions confirmed by the caller (or all transactions for Admin).
    /// </summary>
    /// <param name="filter">History filters (request type, date range, pagination).</param>
    /// <response code="200">Gate transaction history returned.</response>
    [HttpGet("history")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<GateHistoryItemDto>>), 200)]
    public async Task<IActionResult> GetHistory([FromQuery] GateHistoryFilterParams filter)
    {
        var result = await _gateWorkflow.GetGateHistoryAsync(CurrentUserId, IsAdmin, filter);
        return Ok(ApiResponse<PagedResult<GateHistoryItemDto>>.Ok(result));
    }

    /// <summary>
    /// Summary metrics for the gate dashboard: ready now, completed today (IN/OUT), and average time-to-gate.
    /// </summary>
    /// <response code="200">Gate summary metrics returned.</response>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(ApiResponse<GateSummaryDto>), 200)]
    public async Task<IActionResult> GetSummary()
    {
        var result = await _gateWorkflow.GetSummaryAsync();
        return Ok(ApiResponse<GateSummaryDto>.Ok(result));
    }
}

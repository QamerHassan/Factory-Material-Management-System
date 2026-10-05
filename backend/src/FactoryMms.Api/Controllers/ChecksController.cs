using System;
using System.Security.Claims;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Checks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Application.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FactoryMms.Api.Controllers;

/// <summary>
/// Checker / Inspector physical inspection workflow.
/// Role required: CHECKER or ADMIN (permission: check.perform).
/// </summary>
[ApiController]
[Route("api/v1/[controller]")]
[Authorize(Policy = "CanPerformCheck")]
public class ChecksController : ControllerBase
{
    private readonly ICheckWorkflowService _checkService;
    private readonly IValidator<SubmitInspectionDto> _submitValidator;

    public ChecksController(
        ICheckWorkflowService checkService,
        IValidator<SubmitInspectionDto> submitValidator)
    {
        _checkService = checkService;
        _submitValidator = submitValidator;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsAdmin => User.IsInRole("ADMIN");
    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>
    /// Pending checks queue (requests currently in PENDING_CHECK).
    /// Default order is oldest submitted first.
    /// </summary>
    [HttpGet("pending")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<PendingCheckDto>>), 200)]
    public async Task<IActionResult> GetPending([FromQuery] PendingCheckFilterParams filter)
    {
        var result = await _checkService.GetPendingChecksAsync(filter);
        return Ok(ApiResponse<PagedResult<PendingCheckDto>>.Ok(result));
    }

    /// <summary>
    /// Full detail of a request for physical inspection.
    /// Includes items, units, requested quantities, and available stock (for OUT).
    /// </summary>
    [HttpGet("{requestId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<CheckDetailDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> GetDetail([FromRoute] Guid requestId)
    {
        var detail = await _checkService.GetCheckDetailAsync(requestId, CurrentUserId, IsAdmin);
        return Ok(ApiResponse<CheckDetailDto>.Ok(detail));
    }

    /// <summary>
    /// Submit physical inspection (ACCEPTED or REJECTED) with item-level actual quantities.
    /// Accepted inspections move the request to PENDING_APPROVAL.
    /// Rejected inspections move the request to REJECTED_CHECK.
    /// </summary>
    [HttpPost("{requestId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<MaterialRequestDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> SubmitInspection(
        [FromRoute] Guid requestId,
        [FromBody] SubmitInspectionDto dto)
    {
        var valResult = await _submitValidator.ValidateAsync(dto);
        if (!valResult.IsValid)
            throw new ValidationException(valResult.Errors);

        var result = await _checkService.SubmitInspectionAsync(requestId, dto, CurrentUserId, ClientIp);
        return Ok(ApiResponse<MaterialRequestDto>.Ok(result, $"Inspection {dto.Result.ToUpperInvariant()} successfully recorded."));
    }

    /// <summary>
    /// Inspection history for the current checker.
    /// </summary>
    [HttpGet("history")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<InspectionHistoryDto>>), 200)]
    public async Task<IActionResult> GetHistory([FromQuery] InspectionHistoryFilterParams filter)
    {
        var result = await _checkService.GetInspectionHistoryAsync(CurrentUserId, filter);
        return Ok(ApiResponse<PagedResult<InspectionHistoryDto>>.Ok(result));
    }

    /// <summary>
    /// Dashboard summary counts for the checker (pending now, accepted today, rejected today, avg wait time).
    /// </summary>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(ApiResponse<CheckSummaryDto>), 200)]
    public async Task<IActionResult> GetSummary()
    {
        var summary = await _checkService.GetCheckSummaryAsync(CurrentUserId);
        return Ok(ApiResponse<CheckSummaryDto>.Ok(summary));
    }
}

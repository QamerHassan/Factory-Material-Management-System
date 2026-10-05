using System;
using System.Security.Claims;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Approvals;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Application.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FactoryMms.Api.Controllers;

/// <summary>
/// Manager approval workflow for factory material requests.
/// Role required: MANAGER or ADMIN (permission: approval.decide).
/// </summary>
[ApiController]
[Route("api/v1/[controller]")]
[Authorize(Policy = "CanApproveRequest")]
public class ApprovalsController : ControllerBase
{
    private readonly IApprovalWorkflowService _approvalService;
    private readonly IValidator<SubmitApprovalDto> _submitValidator;

    public ApprovalsController(
        IApprovalWorkflowService approvalService,
        IValidator<SubmitApprovalDto> submitValidator)
    {
        _approvalService = approvalService;
        _submitValidator = submitValidator;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsAdmin => User.IsInRole("ADMIN");
    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>
    /// Pending approvals queue (requests currently in PENDING_APPROVAL).
    /// Default order is oldest first (FIFO).
    /// </summary>
    [HttpGet("pending")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<PendingApprovalDto>>), 200)]
    public async Task<IActionResult> GetPending([FromQuery] PendingApprovalFilterParams filter)
    {
        var result = await _approvalService.GetPendingApprovalsAsync(filter);
        return Ok(ApiResponse<PagedResult<PendingApprovalDto>>.Ok(result));
    }

    /// <summary>
    /// Dashboard summary counts for manager approvals (pending count, approved today, rejected today, oldest pending wait).
    /// </summary>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(ApiResponse<ApprovalSummaryDto>), 200)]
    public async Task<IActionResult> GetSummary()
    {
        var result = await _approvalService.GetApprovalSummaryAsync(CurrentUserId);
        return Ok(ApiResponse<ApprovalSummaryDto>.Ok(result));
    }

    /// <summary>
    /// Full detail of a request for manager approval, including inspection data and item-level variance.
    /// </summary>
    [HttpGet("{requestId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<ApprovalDetailDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetDetail([FromRoute] Guid requestId)
    {
        var detail = await _approvalService.GetApprovalDetailAsync(requestId, CurrentUserId, IsAdmin);
        return Ok(ApiResponse<ApprovalDetailDto>.Ok(detail));
    }

    /// <summary>
    /// Submit manager approval decision (APPROVED or REJECTED).
    /// Approved requests advance to READY_FOR_GATE.
    /// Rejected requests transition to REJECTED_APPROVAL.
    /// </summary>
    [HttpPost("{requestId:guid}/decide")]
    [HttpPost("{requestId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<MaterialRequestDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> SubmitDecision(
        [FromRoute] Guid requestId,
        [FromBody] SubmitApprovalDto dto)
    {
        var valResult = await _submitValidator.ValidateAsync(dto);
        if (!valResult.IsValid)
            throw new ValidationException(valResult.Errors);

        var result = await _approvalService.SubmitApprovalAsync(requestId, dto, CurrentUserId, ClientIp);
        var msg = dto.Action.ToUpperInvariant() == "APPROVED"
            ? "Request approved and advanced to READY_FOR_GATE."
            : "Request rejected.";
        return Ok(ApiResponse<MaterialRequestDto>.Ok(result, msg));
    }

    /// <summary>
    /// Approval history of decisions made by managers.
    /// </summary>
    [HttpGet("history")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ApprovalHistoryItemDto>>), 200)]
    public async Task<IActionResult> GetHistory([FromQuery] ApprovalHistoryFilterParams filter)
    {
        var result = await _approvalService.GetApprovalHistoryAsync(CurrentUserId, IsAdmin, filter);
        return Ok(ApiResponse<PagedResult<ApprovalHistoryItemDto>>.Ok(result));
    }
}

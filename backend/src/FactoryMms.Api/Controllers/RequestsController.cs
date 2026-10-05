using System;
using System.Security.Claims;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Application.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FactoryMms.Api.Controllers;

/// <summary>
/// Material Request lifecycle — create, submit, cancel, list, view.
/// Roles: EMPLOYEE (own requests), ADMIN/MANAGER (all requests, read-only list/view).
/// CHECKER and GATE_OPERATOR gain access in Phase 4 / Phase 6.
/// </summary>
[ApiController]
[Route("api/v1/[controller]")]
[Authorize]
public class RequestsController : ControllerBase
{
    private readonly IRequestWorkflowService _workflow;
    private readonly IGateWorkflowService _gateWorkflow;
    private readonly IValidator<CreateRequestDto> _createValidator;
    private readonly IValidator<UpdateRequestDto> _updateValidator;
    private readonly IValidator<CancelRequestDto> _cancelValidator;

    public RequestsController(
        IRequestWorkflowService workflow,
        IGateWorkflowService gateWorkflow,
        IValidator<CreateRequestDto> createValidator,
        IValidator<UpdateRequestDto> updateValidator,
        IValidator<CancelRequestDto> cancelValidator)
    {
        _workflow = workflow;
        _gateWorkflow = gateWorkflow;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _cancelValidator = cancelValidator;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string CurrentRole => User.FindFirstValue(ClaimTypes.Role) ?? "";

    // ── GET /api/v1/requests/summary ─────────────────────────────────────────
    /// <summary>Dashboard counts grouped by status. Scoped by caller's role.</summary>
    [HttpGet("summary")]
    [Authorize(Policy = "CanViewRequests")]
    [ProducesResponseType(typeof(ApiResponse<RequestSummaryDto>), 200)]
    public async Task<IActionResult> GetSummary()
    {
        var result = await _workflow.GetSummaryAsync(CurrentUserId, CurrentRole);
        return Ok(ApiResponse<RequestSummaryDto>.Ok(result));
    }

    // ── GET /api/v1/requests ─────────────────────────────────────────────────
    /// <summary>Paginated list of requests.</summary>
    [HttpGet]
    [Authorize(Policy = "CanViewRequests")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<MaterialRequestDto>>), 200)]
    public async Task<IActionResult> GetList([FromQuery] RequestFilterParams filters)
    {
        var result = await _workflow.GetListAsync(CurrentUserId, CurrentRole, filters);
        return Ok(ApiResponse<PagedResult<MaterialRequestDto>>.Ok(result));
    }

    // ── GET /api/v1/requests/{id} ────────────────────────────────────────────
    /// <summary>Full request detail with items, status history, and QR value.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "CanViewRequests")]
    [ProducesResponseType(typeof(ApiResponse<MaterialRequestDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var result = await _workflow.GetByIdAsync(CurrentUserId, CurrentRole, id);
        return Ok(ApiResponse<MaterialRequestDto>.Ok(result));
    }

    // ── GET /api/v1/requests/{id}/qr ─────────────────────────────────────────
    /// <summary>
    /// Returns QR code PNG image encoding only the request_no.
    /// Available to owner, Manager, Admin for submitted requests; 404 for drafts.
    /// </summary>
    [HttpGet("{id:guid}/qr")]
    [Authorize]
    [ProducesResponseType(typeof(FileContentResult), 200, "image/png")]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetQrImage(Guid id)
    {
        var pngBytes = await _gateWorkflow.GetRequestQrImageAsync(id, CurrentUserId, CurrentRole);
        return File(pngBytes, "image/png");
    }

    // ── POST /api/v1/requests ────────────────────────────────────────────────
    /// <summary>Create a new DRAFT request.</summary>
    [HttpPost]
    [Authorize(Policy = "CanCreateRequest")]
    [ProducesResponseType(typeof(ApiResponse<MaterialRequestDto>), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    public async Task<IActionResult> Create([FromBody] CreateRequestDto dto)
    {
        var validation = await _createValidator.ValidateAsync(dto);
        if (!validation.IsValid) throw new ValidationException(validation.Errors);

        var result = await _workflow.CreateDraftAsync(CurrentUserId, dto);
        return CreatedAtAction(nameof(GetById), new { id = result.Id },
            ApiResponse<MaterialRequestDto>.Ok(result, "Draft created."));
    }

    // ── PUT /api/v1/requests/{id} ────────────────────────────────────────────
    /// <summary>Edit a DRAFT request (owner only).</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "CanCreateRequest")]
    [ProducesResponseType(typeof(ApiResponse<MaterialRequestDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateRequestDto dto)
    {
        var validation = await _updateValidator.ValidateAsync(dto);
        if (!validation.IsValid) throw new ValidationException(validation.Errors);

        var result = await _workflow.UpdateDraftAsync(CurrentUserId, id, dto);
        return Ok(ApiResponse<MaterialRequestDto>.Ok(result, "Draft updated."));
    }

    // ── POST /api/v1/requests/{id}/submit ────────────────────────────────────
    /// <summary>Submit a DRAFT → PENDING_CHECK.</summary>
    [HttpPost("{id:guid}/submit")]
    [Authorize(Policy = "CanCreateRequest")]
    [ProducesResponseType(typeof(ApiResponse<MaterialRequestDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Submit(Guid id)
    {
        var result = await _workflow.SubmitAsync(CurrentUserId, id);
        return Ok(ApiResponse<MaterialRequestDto>.Ok(result, "Request submitted and moved to pending check."));
    }

    // ── POST /api/v1/requests/{id}/cancel ────────────────────────────────────
    /// <summary>Cancel a request (owner or Admin).</summary>
    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = "CanViewRequests")]
    [ProducesResponseType(typeof(ApiResponse<MaterialRequestDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelRequestDto dto)
    {
        var validation = await _cancelValidator.ValidateAsync(dto);
        if (!validation.IsValid) throw new ValidationException(validation.Errors);

        var result = await _workflow.CancelAsync(CurrentUserId, id, dto);
        return Ok(ApiResponse<MaterialRequestDto>.Ok(result, "Request cancelled."));
    }
}

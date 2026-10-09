using System;
using System.Security.Claims;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Inventory;
using FactoryMms.Application.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FactoryMms.Api.Controllers;

/// <summary>
/// Dual-custody stock adjustments controller.
/// Allows authorized personnel to request inventory adjustments and a second authorized user (manager) to decide.
/// </summary>
[ApiController]
[Route("api/v1/stock-adjustments")]
[Authorize(Policy = "CanAdjustInventory")]
public class StockAdjustmentsController : ControllerBase
{
    private readonly IStockAdjustmentService _adjustmentService;
    private readonly IValidator<CreateAdjustmentDto> _createValidator;
    private readonly IValidator<DecideAdjustmentDto> _decideValidator;

    public StockAdjustmentsController(
        IStockAdjustmentService adjustmentService,
        IValidator<CreateAdjustmentDto> createValidator,
        IValidator<DecideAdjustmentDto> decideValidator)
    {
        _adjustmentService = adjustmentService;
        _createValidator = createValidator;
        _decideValidator = decideValidator;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>
    /// Creates a new pending stock adjustment request.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<StockAdjustmentDto>), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    public async Task<IActionResult> CreateAdjustment([FromBody] CreateAdjustmentDto dto)
    {
        var validation = await _createValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var result = await _adjustmentService.CreateAdjustmentAsync(dto, CurrentUserId);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, ApiResponse<StockAdjustmentDto>.Ok(result, "Stock adjustment requested successfully."));
    }

    /// <summary>
    /// Lists stock adjustment requests with filtering and pagination.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<StockAdjustmentDto>>), 200)]
    public async Task<IActionResult> GetAdjustments([FromQuery] StockAdjustmentFilterParams filter)
    {
        var result = await _adjustmentService.GetAdjustmentsAsync(filter);
        return Ok(ApiResponse<PagedResult<StockAdjustmentDto>>.Ok(result));
    }

    /// <summary>
    /// Gets details of a specific stock adjustment request.
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<StockAdjustmentDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetById([FromRoute] Guid id)
    {
        var result = await _adjustmentService.GetAdjustmentByIdAsync(id);
        return Ok(ApiResponse<StockAdjustmentDto>.Ok(result));
    }

    /// <summary>
    /// Approves or rejects a pending stock adjustment (dual custody - decider cannot be the creator).
    /// </summary>
    [HttpPost("{id:guid}/decide")]
    [ProducesResponseType(typeof(ApiResponse<StockAdjustmentDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> DecideAdjustment([FromRoute] Guid id, [FromBody] DecideAdjustmentDto dto)
    {
        var validation = await _decideValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var result = await _adjustmentService.DecideAdjustmentAsync(id, dto, CurrentUserId);
        return Ok(ApiResponse<StockAdjustmentDto>.Ok(result, $"Stock adjustment {dto.Action.ToLowerInvariant()} successfully."));
    }
}

using System;
using System.Security.Claims;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.MasterData;
using FactoryMms.Application.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FactoryMms.Api.Controllers;

/// <summary>
/// Endpoints for managing units of measure.
/// </summary>
[ApiController]
[Route("api/v1/units")]
[Produces("application/json")]
[Tags("Units")]
public class UnitsController : ControllerBase
{
    private readonly IUnitService _unitService;
    private readonly IValidator<CreateUnitDto> _createValidator;
    private readonly IValidator<UpdateUnitDto> _updateValidator;

    public UnitsController(
        IUnitService unitService,
        IValidator<CreateUnitDto> createValidator,
        IValidator<UpdateUnitDto> updateValidator)
    {
        _unitService = unitService;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    /// <summary>
    /// Gets a paginated list of units of measure with optional search.
    /// </summary>
    [HttpGet]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<UnitDto>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    public async Task<IActionResult> GetAll([FromQuery] PaginationParams pagination)
    {
        var result = await _unitService.GetAllAsync(pagination);
        return Ok(ApiResponse<PagedResult<UnitDto>>.Ok(result));
    }

    /// <summary>
    /// Gets a single unit by its unique ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<UnitDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetById([FromRoute] Guid id)
    {
        var result = await _unitService.GetByIdAsync(id);
        return Ok(ApiResponse<UnitDto>.Ok(result));
    }

    /// <summary>
    /// Creates a new unit of measure.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<UnitDto>), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Create([FromBody] CreateUnitDto dto)
    {
        var validation = await _createValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var userId = GetCurrentUserId();
        var ip = GetClientIp();
        var result = await _unitService.CreateAsync(dto, userId, ip);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, ApiResponse<UnitDto>.Ok(result, "Unit created successfully."));
    }

    /// <summary>
    /// Updates an existing unit of measure.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<UnitDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] UpdateUnitDto dto)
    {
        var validation = await _updateValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var userId = GetCurrentUserId();
        var ip = GetClientIp();
        var result = await _unitService.UpdateAsync(id, dto, userId, ip);
        return Ok(ApiResponse<UnitDto>.Ok(result, "Unit updated successfully."));
    }

    private Guid? GetCurrentUserId()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(idClaim, out var id) ? id : null;
    }

    private string? GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}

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
/// Endpoints for managing catalog materials and inventory stock parameters.
/// </summary>
[ApiController]
[Route("api/v1/materials")]
[Produces("application/json")]
[Tags("Materials")]
public class MaterialsController : ControllerBase
{
    private readonly IMaterialService _materialService;
    private readonly IValidator<CreateMaterialDto> _createValidator;
    private readonly IValidator<UpdateMaterialDto> _updateValidator;

    public MaterialsController(
        IMaterialService materialService,
        IValidator<CreateMaterialDto> createValidator,
        IValidator<UpdateMaterialDto> updateValidator)
    {
        _materialService = materialService;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    /// <summary>
    /// Gets a paginated list of materials with category, unit, stock information, and optional low-stock filter.
    /// </summary>
    [HttpGet]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<MaterialDto>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    public async Task<IActionResult> GetAll([FromQuery] MaterialFilterParams filter)
    {
        var result = await _materialService.GetAllAsync(filter);
        return Ok(ApiResponse<PagedResult<MaterialDto>>.Ok(result));
    }

    /// <summary>
    /// Gets a single material by its unique ID, including current stock and status.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<MaterialDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetById([FromRoute] Guid id)
    {
        var result = await _materialService.GetByIdAsync(id);
        return Ok(ApiResponse<MaterialDto>.Ok(result));
    }

    /// <summary>
    /// Creates a new material and initializes an inventory stock record with zero quantity.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<MaterialDto>), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Create([FromBody] CreateMaterialDto dto)
    {
        var validation = await _createValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var userId = GetCurrentUserId();
        var ip = GetClientIp();
        var result = await _materialService.CreateAsync(dto, userId, ip);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, ApiResponse<MaterialDto>.Ok(result, "Material created successfully with initial zero stock."));
    }

    /// <summary>
    /// Updates an existing material. Unit change is blocked if inventory transactions or requests already exist.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<MaterialDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] UpdateMaterialDto dto)
    {
        var validation = await _updateValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var userId = GetCurrentUserId();
        var ip = GetClientIp();
        var result = await _materialService.UpdateAsync(id, dto, userId, ip);
        return Ok(ApiResponse<MaterialDto>.Ok(result, "Material updated successfully."));
    }

    /// <summary>
    /// Activates or deactivates a material.
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<MaterialDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> UpdateStatus([FromRoute] Guid id, [FromBody] StatusUpdateDto dto)
    {
        var userId = GetCurrentUserId();
        var ip = GetClientIp();
        var result = await _materialService.UpdateStatusAsync(id, dto.IsActive, userId, ip);
        return Ok(ApiResponse<MaterialDto>.Ok(result, $"Material {(dto.IsActive ? "activated" : "deactivated")} successfully."));
    }

    private Guid? GetCurrentUserId()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(idClaim, out var id) ? id : null;
    }

    private string? GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}

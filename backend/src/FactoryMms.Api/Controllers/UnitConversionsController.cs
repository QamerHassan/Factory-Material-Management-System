using System;
using System.Security.Claims;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.MasterData;
using FactoryMms.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FactoryMms.Api.Controllers;

/// <summary>
/// CRUD for unit conversion factors (global and per-material).
/// Example: 1 BOX = 12 PCS (global), or 1 carton = 24 pcs for a specific material.
/// </summary>
[ApiController]
[Route("api/v1/unit-conversions")]
[Produces("application/json")]
[Tags("Unit Conversions")]
public class UnitConversionsController : ControllerBase
{
    private readonly IUnitConversionService _ucService;

    public UnitConversionsController(IUnitConversionService ucService)
    {
        _ucService = ucService;
    }

    /// <summary>Gets a paginated list of unit conversions with optional filters.</summary>
    [HttpGet]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<UnitConversionDto>>), 200)]
    public async Task<IActionResult> GetAll([FromQuery] UnitConversionFilterParams filter)
    {
        var result = await _ucService.GetAllAsync(filter);
        return Ok(ApiResponse<PagedResult<UnitConversionDto>>.Ok(result));
    }

    /// <summary>Gets a single unit conversion by ID.</summary>
    [HttpGet("{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<UnitConversionDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetById([FromRoute] Guid id)
    {
        var result = await _ucService.GetByIdAsync(id);
        return Ok(ApiResponse<UnitConversionDto>.Ok(result));
    }

    /// <summary>Creates a new unit conversion. MaterialId = null means global.</summary>
    [HttpPost]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<UnitConversionDto>), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Create([FromBody] CreateUnitConversionDto dto)
    {
        var result = await _ucService.CreateAsync(dto, GetCurrentUserId(), GetClientIp());
        return CreatedAtAction(nameof(GetById), new { id = result.Id },
            ApiResponse<UnitConversionDto>.Ok(result, "Unit conversion created successfully."));
    }

    /// <summary>Updates the factor of an existing unit conversion.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<UnitConversionDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] UpdateUnitConversionDto dto)
    {
        var result = await _ucService.UpdateAsync(id, dto, GetCurrentUserId(), GetClientIp());
        return Ok(ApiResponse<UnitConversionDto>.Ok(result, "Unit conversion updated successfully."));
    }

    /// <summary>Deletes a unit conversion.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> Delete([FromRoute] Guid id)
    {
        await _ucService.DeleteAsync(id, GetCurrentUserId(), GetClientIp());
        return NoContent();
    }

    private Guid? GetCurrentUserId()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(idClaim, out var id) ? id : null;
    }

    private string? GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}

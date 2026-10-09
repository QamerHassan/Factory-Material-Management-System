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
/// CRUD for storage locations (dry stores, cold rooms, freezers, ambient shelves).
/// </summary>
[ApiController]
[Route("api/v1/storage-locations")]
[Produces("application/json")]
[Tags("Storage Locations")]
public class StorageLocationsController : ControllerBase
{
    private readonly IStorageLocationService _locationService;

    public StorageLocationsController(IStorageLocationService locationService)
    {
        _locationService = locationService;
    }

    /// <summary>Gets a paginated list of storage locations.</summary>
    [HttpGet]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<StorageLocationDto>>), 200)]
    public async Task<IActionResult> GetAll([FromQuery] StorageLocationFilterParams filter)
    {
        var result = await _locationService.GetAllAsync(filter);
        return Ok(ApiResponse<PagedResult<StorageLocationDto>>.Ok(result));
    }

    /// <summary>Gets a single storage location by ID.</summary>
    [HttpGet("{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<StorageLocationDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetById([FromRoute] Guid id)
    {
        var result = await _locationService.GetByIdAsync(id);
        return Ok(ApiResponse<StorageLocationDto>.Ok(result));
    }

    /// <summary>Creates a new storage location.</summary>
    [HttpPost]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<StorageLocationDto>), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Create([FromBody] CreateStorageLocationDto dto)
    {
        var result = await _locationService.CreateAsync(dto, GetCurrentUserId(), GetClientIp());
        return CreatedAtAction(nameof(GetById), new { id = result.Id },
            ApiResponse<StorageLocationDto>.Ok(result, "Storage location created successfully."));
    }

    /// <summary>Updates an existing storage location.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<StorageLocationDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] UpdateStorageLocationDto dto)
    {
        var result = await _locationService.UpdateAsync(id, dto, GetCurrentUserId(), GetClientIp());
        return Ok(ApiResponse<StorageLocationDto>.Ok(result, "Storage location updated successfully."));
    }

    /// <summary>Activates or deactivates a storage location.</summary>
    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<StorageLocationDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> UpdateStatus([FromRoute] Guid id, [FromBody] StatusUpdateDto dto)
    {
        var result = await _locationService.UpdateStatusAsync(id, dto.IsActive, GetCurrentUserId(), GetClientIp());
        return Ok(ApiResponse<StorageLocationDto>.Ok(result,
            $"Storage location {(dto.IsActive ? "activated" : "deactivated")} successfully."));
    }

    private Guid? GetCurrentUserId()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(idClaim, out var id) ? id : null;
    }

    private string? GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}

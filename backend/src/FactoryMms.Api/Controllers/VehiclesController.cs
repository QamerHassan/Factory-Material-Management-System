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
/// Endpoints for managing transport vehicles.
/// </summary>
[ApiController]
[Route("api/v1/vehicles")]
[Produces("application/json")]
[Tags("Vehicles")]
public class VehiclesController : ControllerBase
{
    private readonly IVehicleService _vehicleService;
    private readonly IValidator<CreateVehicleDto> _createValidator;
    private readonly IValidator<UpdateVehicleDto> _updateValidator;

    public VehiclesController(
        IVehicleService vehicleService,
        IValidator<CreateVehicleDto> createValidator,
        IValidator<UpdateVehicleDto> updateValidator)
    {
        _vehicleService = vehicleService;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    /// <summary>
    /// Gets a paginated list of vehicles with optional search and active status filter.
    /// </summary>
    [HttpGet]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<VehicleDto>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    public async Task<IActionResult> GetAll([FromQuery] PaginationParams pagination)
    {
        var result = await _vehicleService.GetAllAsync(pagination);
        return Ok(ApiResponse<PagedResult<VehicleDto>>.Ok(result));
    }

    /// <summary>
    /// Gets a single vehicle by its unique ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<VehicleDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetById([FromRoute] Guid id)
    {
        var result = await _vehicleService.GetByIdAsync(id);
        return Ok(ApiResponse<VehicleDto>.Ok(result));
    }

    /// <summary>
    /// Creates a new transport vehicle.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<VehicleDto>), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Create([FromBody] CreateVehicleDto dto)
    {
        var validation = await _createValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var userId = GetCurrentUserId();
        var ip = GetClientIp();
        var result = await _vehicleService.CreateAsync(dto, userId, ip);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, ApiResponse<VehicleDto>.Ok(result, "Vehicle created successfully."));
    }

    /// <summary>
    /// Updates an existing transport vehicle.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<VehicleDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] UpdateVehicleDto dto)
    {
        var validation = await _updateValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var userId = GetCurrentUserId();
        var ip = GetClientIp();
        var result = await _vehicleService.UpdateAsync(id, dto, userId, ip);
        return Ok(ApiResponse<VehicleDto>.Ok(result, "Vehicle updated successfully."));
    }

    /// <summary>
    /// Activates or deactivates a transport vehicle.
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<VehicleDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> UpdateStatus([FromRoute] Guid id, [FromBody] StatusUpdateDto dto)
    {
        var userId = GetCurrentUserId();
        var ip = GetClientIp();
        var result = await _vehicleService.UpdateStatusAsync(id, dto.IsActive, userId, ip);
        return Ok(ApiResponse<VehicleDto>.Ok(result, $"Vehicle {(dto.IsActive ? "activated" : "deactivated")} successfully."));
    }

    private Guid? GetCurrentUserId()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(idClaim, out var id) ? id : null;
    }

    private string? GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}

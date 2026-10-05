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
/// Endpoints for managing transport drivers.
/// </summary>
[ApiController]
[Route("api/v1/drivers")]
[Produces("application/json")]
[Tags("Drivers")]
public class DriversController : ControllerBase
{
    private readonly IDriverService _driverService;
    private readonly IValidator<CreateDriverDto> _createValidator;
    private readonly IValidator<UpdateDriverDto> _updateValidator;

    public DriversController(
        IDriverService driverService,
        IValidator<CreateDriverDto> createValidator,
        IValidator<UpdateDriverDto> updateValidator)
    {
        _driverService = driverService;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    /// <summary>
    /// Gets a paginated list of drivers with optional search and active status filter.
    /// </summary>
    [HttpGet]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DriverDto>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    public async Task<IActionResult> GetAll([FromQuery] PaginationParams pagination)
    {
        var result = await _driverService.GetAllAsync(pagination);
        return Ok(ApiResponse<PagedResult<DriverDto>>.Ok(result));
    }

    /// <summary>
    /// Gets a single driver by unique ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<DriverDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetById([FromRoute] Guid id)
    {
        var result = await _driverService.GetByIdAsync(id);
        return Ok(ApiResponse<DriverDto>.Ok(result));
    }

    /// <summary>
    /// Creates a new driver.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<DriverDto>), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    public async Task<IActionResult> Create([FromBody] CreateDriverDto dto)
    {
        var validation = await _createValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var userId = GetCurrentUserId();
        var ip = GetClientIp();
        var result = await _driverService.CreateAsync(dto, userId, ip);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, ApiResponse<DriverDto>.Ok(result, "Driver created successfully."));
    }

    /// <summary>
    /// Updates an existing driver.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<DriverDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] UpdateDriverDto dto)
    {
        var validation = await _updateValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var userId = GetCurrentUserId();
        var ip = GetClientIp();
        var result = await _driverService.UpdateAsync(id, dto, userId, ip);
        return Ok(ApiResponse<DriverDto>.Ok(result, "Driver updated successfully."));
    }

    /// <summary>
    /// Activates or deactivates a driver.
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<DriverDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> UpdateStatus([FromRoute] Guid id, [FromBody] StatusUpdateDto dto)
    {
        var userId = GetCurrentUserId();
        var ip = GetClientIp();
        var result = await _driverService.UpdateStatusAsync(id, dto.IsActive, userId, ip);
        return Ok(ApiResponse<DriverDto>.Ok(result, $"Driver {(dto.IsActive ? "activated" : "deactivated")} successfully."));
    }

    private Guid? GetCurrentUserId()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(idClaim, out var id) ? id : null;
    }

    private string? GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}

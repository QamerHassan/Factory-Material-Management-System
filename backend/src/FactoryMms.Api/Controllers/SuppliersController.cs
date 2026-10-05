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
/// Endpoints for managing material suppliers and vendors.
/// </summary>
[ApiController]
[Route("api/v1/suppliers")]
[Produces("application/json")]
[Tags("Suppliers")]
public class SuppliersController : ControllerBase
{
    private readonly ISupplierService _supplierService;
    private readonly IValidator<CreateSupplierDto> _createValidator;
    private readonly IValidator<UpdateSupplierDto> _updateValidator;

    public SuppliersController(
        ISupplierService supplierService,
        IValidator<CreateSupplierDto> createValidator,
        IValidator<UpdateSupplierDto> updateValidator)
    {
        _supplierService = supplierService;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    /// <summary>
    /// Gets a paginated list of suppliers with optional search and active status filter.
    /// </summary>
    [HttpGet]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<SupplierDto>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    public async Task<IActionResult> GetAll([FromQuery] PaginationParams pagination)
    {
        var result = await _supplierService.GetAllAsync(pagination);
        return Ok(ApiResponse<PagedResult<SupplierDto>>.Ok(result));
    }

    /// <summary>
    /// Gets a single supplier by its unique ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<SupplierDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetById([FromRoute] Guid id)
    {
        var result = await _supplierService.GetByIdAsync(id);
        return Ok(ApiResponse<SupplierDto>.Ok(result));
    }

    /// <summary>
    /// Creates a new supplier.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<SupplierDto>), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Create([FromBody] CreateSupplierDto dto)
    {
        var validation = await _createValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var userId = GetCurrentUserId();
        var ip = GetClientIp();
        var result = await _supplierService.CreateAsync(dto, userId, ip);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, ApiResponse<SupplierDto>.Ok(result, "Supplier created successfully."));
    }

    /// <summary>
    /// Updates an existing supplier.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<SupplierDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] UpdateSupplierDto dto)
    {
        var validation = await _updateValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var userId = GetCurrentUserId();
        var ip = GetClientIp();
        var result = await _supplierService.UpdateAsync(id, dto, userId, ip);
        return Ok(ApiResponse<SupplierDto>.Ok(result, "Supplier updated successfully."));
    }

    /// <summary>
    /// Activates or deactivates a supplier.
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<SupplierDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ErrorResponse), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> UpdateStatus([FromRoute] Guid id, [FromBody] StatusUpdateDto dto)
    {
        var userId = GetCurrentUserId();
        var ip = GetClientIp();
        var result = await _supplierService.UpdateStatusAsync(id, dto.IsActive, userId, ip);
        return Ok(ApiResponse<SupplierDto>.Ok(result, $"Supplier {(dto.IsActive ? "activated" : "deactivated")} successfully."));
    }

    private Guid? GetCurrentUserId()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(idClaim, out var id) ? id : null;
    }

    private string? GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}

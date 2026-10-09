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
/// CRUD for customer / destination master (retail shops, distributors, event orders).
/// Used to set the destination on OUT material requests.
/// </summary>
[ApiController]
[Route("api/v1/customers")]
[Produces("application/json")]
[Tags("Customers")]
public class CustomersController : ControllerBase
{
    private readonly ICustomerService _customerService;

    public CustomersController(ICustomerService customerService)
    {
        _customerService = customerService;
    }

    /// <summary>Gets a paginated, filterable list of customers.</summary>
    [HttpGet]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<CustomerDto>>), 200)]
    public async Task<IActionResult> GetAll([FromQuery] CustomerFilterParams filter)
    {
        var result = await _customerService.GetAllAsync(filter);
        return Ok(ApiResponse<PagedResult<CustomerDto>>.Ok(result));
    }

    /// <summary>Gets a single customer by ID.</summary>
    [HttpGet("{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<CustomerDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetById([FromRoute] Guid id)
    {
        var result = await _customerService.GetByIdAsync(id);
        return Ok(ApiResponse<CustomerDto>.Ok(result));
    }

    /// <summary>Creates a new customer.</summary>
    [HttpPost]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<CustomerDto>), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Create([FromBody] CreateCustomerDto dto)
    {
        var result = await _customerService.CreateAsync(dto, GetCurrentUserId(), GetClientIp());
        return CreatedAtAction(nameof(GetById), new { id = result.Id },
            ApiResponse<CustomerDto>.Ok(result, "Customer created successfully."));
    }

    /// <summary>Updates an existing customer.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<CustomerDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] UpdateCustomerDto dto)
    {
        var result = await _customerService.UpdateAsync(id, dto, GetCurrentUserId(), GetClientIp());
        return Ok(ApiResponse<CustomerDto>.Ok(result, "Customer updated successfully."));
    }

    /// <summary>Activates or deactivates a customer.</summary>
    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = "CanManageMasterData")]
    [ProducesResponseType(typeof(ApiResponse<CustomerDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> UpdateStatus([FromRoute] Guid id, [FromBody] StatusUpdateDto dto)
    {
        var result = await _customerService.UpdateStatusAsync(id, dto.IsActive, GetCurrentUserId(), GetClientIp());
        return Ok(ApiResponse<CustomerDto>.Ok(result,
            $"Customer {(dto.IsActive ? "activated" : "deactivated")} successfully."));
    }

    private Guid? GetCurrentUserId()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(idClaim, out var id) ? id : null;
    }

    private string? GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}

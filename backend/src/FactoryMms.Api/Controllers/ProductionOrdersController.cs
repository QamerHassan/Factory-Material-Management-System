using System;
using System.Security.Claims;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.ProductionOrders;
using FactoryMms.Application.Exceptions;
using FactoryMms.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FactoryMms.Api.Controllers;

/// <summary>
/// Production Order management, lifecycle transitions, FEFO ingredient/packaging reservations.
/// </summary>
[ApiController]
[Route("api/v1/production-orders")]
[Produces("application/json")]
[Tags("Production Orders")]
public class ProductionOrdersController : ControllerBase
{
    private readonly IProductionOrderService _orderService;

    public ProductionOrdersController(IProductionOrderService orderService)
    {
        _orderService = orderService;
    }

    /// <summary>Lists production orders with optional filtering and pagination (Production, Manager, Admin).</summary>
    [HttpGet]
    [Authorize(Roles = "PRODUCTION,MANAGER,ADMIN")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ProductionOrderDto>>), 200)]
    public async Task<IActionResult> GetAll([FromQuery] ProductionOrderFilterParams filter)
    {
        var result = await _orderService.GetAllAsync(filter);
        return Ok(ApiResponse<PagedResult<ProductionOrderDto>>.Ok(result));
    }

    /// <summary>Gets a single production order by ID including allocated batches (Production, Manager, Admin).</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Roles = "PRODUCTION,MANAGER,ADMIN")]
    [ProducesResponseType(typeof(ApiResponse<ProductionOrderDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetById([FromRoute] Guid id)
    {
        var result = await _orderService.GetByIdAsync(id);
        return Ok(ApiResponse<ProductionOrderDto>.Ok(result));
    }

    /// <summary>Creates a new production order in DRAFT status (Production role only; Admin has view only).</summary>
    [HttpPost]
    [Authorize(Roles = "PRODUCTION")]
    [ProducesResponseType(typeof(ApiResponse<ProductionOrderDto>), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    public async Task<IActionResult> Create([FromBody] CreateProductionOrderDto dto)
    {
        var result = await _orderService.CreateAsync(dto, CurrentUserId);
        return CreatedAtAction(nameof(GetById), new { id = result.Id },
            ApiResponse<ProductionOrderDto>.Ok(result, "Production order created successfully in DRAFT."));
    }

    /// <summary>Submits a DRAFT order for Manager approval (Production role only).</summary>
    [HttpPost("{id:guid}/submit")]
    [Authorize(Roles = "PRODUCTION")]
    [ProducesResponseType(typeof(ApiResponse<ProductionOrderDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> Submit([FromRoute] Guid id, [FromBody] TransitionOrderDto? dto)
    {
        var result = await _orderService.SubmitAsync(id, CurrentUserId, dto?.Remarks);
        return Ok(ApiResponse<ProductionOrderDto>.Ok(result, "Production order submitted for approval."));
    }

    /// <summary>Approves an order and reserves all ingredients &amp; packaging FEFO (Manager role only; Creator != Approver).</summary>
    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = "MANAGER")]
    [ProducesResponseType(typeof(ApiResponse<ProductionOrderDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> Approve([FromRoute] Guid id, [FromBody] TransitionOrderDto? dto)
    {
        var result = await _orderService.ApproveAsync(id, CurrentUserId, dto?.Remarks);
        return Ok(ApiResponse<ProductionOrderDto>.Ok(result, "Production order approved and batches reserved FEFO."));
    }

    /// <summary>Rejects an order and releases any reserved batches (Manager role only).</summary>
    [HttpPost("{id:guid}/reject")]
    [Authorize(Roles = "MANAGER")]
    [ProducesResponseType(typeof(ApiResponse<ProductionOrderDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> Reject([FromRoute] Guid id, [FromBody] RejectOrderDto dto)
    {
        var result = await _orderService.RejectAsync(id, CurrentUserId, dto.Reason);
        return Ok(ApiResponse<ProductionOrderDto>.Ok(result, "Production order rejected."));
    }

    /// <summary>Starts production on an APPROVED order (Production role only).</summary>
    [HttpPost("{id:guid}/start")]
    [Authorize(Roles = "PRODUCTION")]
    [ProducesResponseType(typeof(ApiResponse<ProductionOrderDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> Start([FromRoute] Guid id, [FromBody] TransitionOrderDto? dto)
    {
        var result = await _orderService.StartAsync(id, CurrentUserId, dto?.Remarks);
        return Ok(ApiResponse<ProductionOrderDto>.Ok(result, "Production order execution started."));
    }

    /// <summary>Cancels a production order and releases any reserved batches (Production or Manager).</summary>
    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = "PRODUCTION,MANAGER")]
    [ProducesResponseType(typeof(ApiResponse<ProductionOrderDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> Cancel([FromRoute] Guid id, [FromBody] RejectOrderDto dto)
    {
        var result = await _orderService.CancelAsync(id, CurrentUserId, dto.Reason);
        return Ok(ApiResponse<ProductionOrderDto>.Ok(result, "Production order cancelled and reservations released."));
    }

    private Guid CurrentUserId
    {
        get
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (Guid.TryParse(claim, out var id)) return id;
            throw new System.Security.Authentication.InvalidCredentialException("User ID could not be identified from authentication token.");
        }
    }
}

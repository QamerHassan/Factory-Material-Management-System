using System;
using System.Security.Claims;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Recipes;
using FactoryMms.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FactoryMms.Api.Controllers;

/// <summary>
/// Recipe (BOM) management and requirement scaling for bakery products.
/// </summary>
[ApiController]
[Route("api/v1/recipes")]
[Produces("application/json")]
[Tags("Recipes")]
public class RecipesController : ControllerBase
{
    private readonly IRecipeService _recipeService;

    public RecipesController(IRecipeService recipeService)
    {
        _recipeService = recipeService;
    }

    /// <summary>Gets a paginated, filterable list of recipes.</summary>
    [HttpGet]
    [Authorize(Policy = "CanViewRecipes")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<RecipeDto>>), 200)]
    public async Task<IActionResult> GetAll([FromQuery] RecipeFilterParams filter)
    {
        var result = await _recipeService.GetAllAsync(filter);
        return Ok(ApiResponse<PagedResult<RecipeDto>>.Ok(result));
    }

    /// <summary>Gets a single recipe by ID.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "CanViewRecipes")]
    [ProducesResponseType(typeof(ApiResponse<RecipeDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetById([FromRoute] Guid id)
    {
        var result = await _recipeService.GetByIdAsync(id);
        return Ok(ApiResponse<RecipeDto>.Ok(result));
    }

    /// <summary>Gets the currently ACTIVE recipe for a product.</summary>
    [HttpGet("product/{productId:guid}/active")]
    [Authorize(Policy = "CanViewRecipes")]
    [ProducesResponseType(typeof(ApiResponse<RecipeDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetActiveByProduct([FromRoute] Guid productId)
    {
        var result = await _recipeService.GetActiveByProductAsync(productId);
        if (result == null)
            return NotFound(new ErrorResponse("NOT_FOUND", $"No active recipe found for product '{productId}'."));

        return Ok(ApiResponse<RecipeDto>.Ok(result));
    }

    /// <summary>Calculates scaled ingredient requirements and checks non-expired available stock shortages.</summary>
    [HttpGet("{id:guid}/requirements")]
    [Authorize(Policy = "CanViewRecipes")]
    [ProducesResponseType(typeof(ApiResponse<RecipeScalingResultDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> CalculateRequirements([FromRoute] Guid id, [FromQuery] decimal outputQuantity)
    {
        var result = await _recipeService.CalculateRequirementsAsync(id, outputQuantity);
        return Ok(ApiResponse<RecipeScalingResultDto>.Ok(result));
    }

    /// <summary>Creates a new recipe (starts as DRAFT with auto-incremented version).</summary>
    [HttpPost]
    [Authorize(Policy = "CanManageRecipes")]
    [ProducesResponseType(typeof(ApiResponse<RecipeDto>), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> Create([FromBody] CreateRecipeDto dto)
    {
        var result = await _recipeService.CreateAsync(dto, GetCurrentUserId(), GetClientIp());
        return CreatedAtAction(nameof(GetById), new { id = result.Id },
            ApiResponse<RecipeDto>.Ok(result, "Recipe created successfully."));
    }

    /// <summary>Updates an existing recipe (cannot update RETIRED recipe).</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "CanManageRecipes")]
    [ProducesResponseType(typeof(ApiResponse<RecipeDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] UpdateRecipeDto dto)
    {
        var result = await _recipeService.UpdateAsync(id, dto, GetCurrentUserId(), GetClientIp());
        return Ok(ApiResponse<RecipeDto>.Ok(result, "Recipe updated successfully."));
    }

    /// <summary>Activates a recipe. Rejects if another version for the same product is already ACTIVE.</summary>
    [HttpPost("{id:guid}/activate")]
    [Authorize(Policy = "CanManageRecipes")]
    [ProducesResponseType(typeof(ApiResponse<RecipeDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    public async Task<IActionResult> Activate([FromRoute] Guid id)
    {
        var result = await _recipeService.ActivateAsync(id, GetCurrentUserId(), GetClientIp());
        return Ok(ApiResponse<RecipeDto>.Ok(result, "Recipe activated successfully."));
    }

    /// <summary>Retires a recipe.</summary>
    [HttpPost("{id:guid}/retire")]
    [Authorize(Policy = "CanManageRecipes")]
    [ProducesResponseType(typeof(ApiResponse<RecipeDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> Retire([FromRoute] Guid id)
    {
        var result = await _recipeService.RetireAsync(id, GetCurrentUserId(), GetClientIp());
        return Ok(ApiResponse<RecipeDto>.Ok(result, "Recipe retired successfully."));
    }

    private Guid? GetCurrentUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(claim, out var id) ? id : null;
    }

    private string? GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}

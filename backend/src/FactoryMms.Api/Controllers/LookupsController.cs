using System.Collections.Generic;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.MasterData;
using FactoryMms.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FactoryMms.Api.Controllers;

/// <summary>
/// Lightweight lookup endpoints for dropdowns and select inputs across forms.
/// </summary>
[ApiController]
[Route("api/v1/lookups")]
[Produces("application/json")]
[Tags("Lookups")]
[Authorize]
public class LookupsController : ControllerBase
{
    private readonly ILookupService _lookupService;

    public LookupsController(ILookupService lookupService)
    {
        _lookupService = lookupService;
    }

    /// <summary>
    /// Gets active material categories for dropdown selection.
    /// </summary>
    [HttpGet("categories")]
    [ProducesResponseType(typeof(ApiResponse<List<LookupDto>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    public async Task<IActionResult> GetCategories()
    {
        var result = await _lookupService.GetCategoriesAsync();
        return Ok(ApiResponse<List<LookupDto>>.Ok(result));
    }

    /// <summary>
    /// Gets units of measure for dropdown selection.
    /// </summary>
    [HttpGet("units")]
    [ProducesResponseType(typeof(ApiResponse<List<LookupDto>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    public async Task<IActionResult> GetUnits()
    {
        var result = await _lookupService.GetUnitsAsync();
        return Ok(ApiResponse<List<LookupDto>>.Ok(result));
    }

    /// <summary>
    /// Gets active catalog materials for dropdown selection.
    /// </summary>
    [HttpGet("materials")]
    [ProducesResponseType(typeof(ApiResponse<List<LookupDto>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    public async Task<IActionResult> GetMaterials()
    {
        var result = await _lookupService.GetMaterialsAsync();
        return Ok(ApiResponse<List<LookupDto>>.Ok(result));
    }

    /// <summary>
    /// Gets active suppliers for dropdown selection.
    /// </summary>
    [HttpGet("suppliers")]
    [ProducesResponseType(typeof(ApiResponse<List<LookupDto>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    public async Task<IActionResult> GetSuppliers()
    {
        var result = await _lookupService.GetSuppliersAsync();
        return Ok(ApiResponse<List<LookupDto>>.Ok(result));
    }

    /// <summary>
    /// Gets active vehicles for dropdown selection.
    /// </summary>
    [HttpGet("vehicles")]
    [ProducesResponseType(typeof(ApiResponse<List<LookupDto>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    public async Task<IActionResult> GetVehicles()
    {
        var result = await _lookupService.GetVehiclesAsync();
        return Ok(ApiResponse<List<LookupDto>>.Ok(result));
    }

    /// <summary>
    /// Gets active drivers for dropdown selection.
    /// </summary>
    [HttpGet("drivers")]
    [ProducesResponseType(typeof(ApiResponse<List<LookupDto>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    public async Task<IActionResult> GetDrivers()
    {
        var result = await _lookupService.GetDriversAsync();
        return Ok(ApiResponse<List<LookupDto>>.Ok(result));
    }

    /// <summary>
    /// Gets active customers (retail shops, distributors, event orders) for dropdown selection.
    /// </summary>
    [HttpGet("customers")]
    [ProducesResponseType(typeof(ApiResponse<List<LookupDto>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    public async Task<IActionResult> GetCustomers()
    {
        var result = await _lookupService.GetCustomersAsync();
        return Ok(ApiResponse<List<LookupDto>>.Ok(result));
    }

    /// <summary>
    /// Gets active storage locations for dropdown selection.
    /// </summary>
    [HttpGet("storage-locations")]
    [ProducesResponseType(typeof(ApiResponse<List<LookupDto>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    public async Task<IActionResult> GetStorageLocations()
    {
        var result = await _lookupService.GetStorageLocationsAsync();
        return Ok(ApiResponse<List<LookupDto>>.Ok(result));
    }
}

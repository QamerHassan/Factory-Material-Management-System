using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Inventory;
using FactoryMms.Application.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FactoryMms.Api.Controllers;

/// <summary>
/// Inventory stock inquiry, transaction ledger, and reconciliation audit services.
/// All GET endpoints are strictly read-only and never modify inventory balances.
/// </summary>
[ApiController]
[Route("api/v1/[controller]")]
public class InventoryController : ControllerBase
{
    private readonly IInventoryService _inventoryService;
    private readonly IValidator<StockFilterParams> _stockFilterValidator;
    private readonly IValidator<MaterialLedgerParams> _ledgerParamsValidator;
    private readonly IValidator<GlobalTransactionFilterParams> _globalTxValidator;

    public InventoryController(
        IInventoryService inventoryService,
        IValidator<StockFilterParams> stockFilterValidator,
        IValidator<MaterialLedgerParams> ledgerParamsValidator,
        IValidator<GlobalTransactionFilterParams> globalTxValidator)
    {
        _inventoryService = inventoryService;
        _stockFilterValidator = stockFilterValidator;
        _ledgerParamsValidator = ledgerParamsValidator;
        _globalTxValidator = globalTxValidator;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>
    /// Inventory KPI summary (active materials, low stock, out of stock, overstock, movements today).
    /// Cross-unit quantities are never summed.
    /// </summary>
    /// <response code="200">Inventory KPIs returned.</response>
    [HttpGet("summary")]
    [Authorize(Policy = "CanViewStock")]
    [ProducesResponseType(typeof(ApiResponse<InventorySummaryDto>), 200)]
    public async Task<IActionResult> GetSummary()
    {
        var result = await _inventoryService.GetSummaryAsync();
        return Ok(ApiResponse<InventorySummaryDto>.Ok(result));
    }

    /// <summary>
    /// Paginated inventory stock balance view with status, min/max thresholds, and pending gate movements.
    /// </summary>
    /// <response code="200">Stock list returned.</response>
    /// <response code="400">Invalid filter parameters.</response>
    [HttpGet("stock")]
    [Authorize(Policy = "CanViewStock")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<StockItemDto>>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    public async Task<IActionResult> GetStock([FromQuery] StockFilterParams filter)
    {
        var validation = await _stockFilterValidator.ValidateAsync(filter);
        if (!validation.IsValid)
            throw new ValidationException(validation.Errors);

        var result = await _inventoryService.GetStockListAsync(filter);
        return Ok(ApiResponse<PagedResult<StockItemDto>>.Ok(result));
    }

    /// <summary>
    /// Detailed material stock header, last 10 movements, and 30-day movement activity counts.
    /// </summary>
    /// <param name="materialId">Material GUID.</param>
    /// <response code="200">Material stock details returned.</response>
    /// <response code="404">Material not found.</response>
    [HttpGet("materials/{materialId:guid}")]
    [Authorize(Policy = "CanViewStock")]
    [ProducesResponseType(typeof(ApiResponse<MaterialStockDetailDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetMaterialDetail([FromRoute] Guid materialId)
    {
        var result = await _inventoryService.GetMaterialDetailAsync(materialId);
        return Ok(ApiResponse<MaterialStockDetailDto>.Ok(result));
    }

    /// <summary>
    /// Single-material ledger statement with opening/closing balances, running balances, and chain continuity check.
    /// </summary>
    /// <param name="materialId">Material GUID.</param>
    /// <param name="query">Date range and transaction type filters.</param>
    /// <response code="200">Material ledger statement returned.</response>
    /// <response code="400">Invalid date range or filters.</response>
    /// <response code="404">Material not found.</response>
    [HttpGet("materials/{materialId:guid}/ledger")]
    [Authorize(Policy = "CanViewLedger")]
    [ProducesResponseType(typeof(ApiResponse<MaterialLedgerStatementDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetMaterialLedger([FromRoute] Guid materialId, [FromQuery] MaterialLedgerParams query)
    {
        var validation = await _ledgerParamsValidator.ValidateAsync(query);
        if (!validation.IsValid)
            throw new ValidationException(validation.Errors);

        var result = await _inventoryService.GetMaterialLedgerAsync(materialId, query);
        return Ok(ApiResponse<MaterialLedgerStatementDto>.Ok(result));
    }

    /// <summary>
    /// Global inventory transaction ledger, ordered newest first by deterministic sequence (seq).
    /// </summary>
    /// <response code="200">Global ledger transactions returned.</response>
    /// <response code="400">Invalid filter parameters.</response>
    [HttpGet("transactions")]
    [Authorize(Policy = "CanViewLedger")]
    [ProducesResponseType(typeof(ApiResponse<GlobalTransactionResultDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    public async Task<IActionResult> GetTransactions([FromQuery] GlobalTransactionFilterParams filter)
    {
        var validation = await _globalTxValidator.ValidateAsync(filter);
        if (!validation.IsValid)
            throw new ValidationException(validation.Errors);

        var result = await _inventoryService.GetGlobalTransactionsAsync(filter);
        return Ok(ApiResponse<GlobalTransactionResultDto>.Ok(result));
    }

    /// <summary>
    /// Run inventory reconciliation audit (Admin only).
    /// Strictly read-only: compares current stock with ledger sum, verifies sequence continuity, and logs audit record without modifying data.
    /// </summary>
    /// <response code="200">Reconciliation audit results returned.</response>
    [HttpPost("reconcile")]
    [Authorize(Policy = "CanReconcileInventory")]
    [ProducesResponseType(typeof(ApiResponse<ReconcileResultDto>), 200)]
    public async Task<IActionResult> Reconcile()
    {
        var result = await _inventoryService.ReconcileInventoryAsync(CurrentUserId, ClientIp);
        return Ok(ApiResponse<ReconcileResultDto>.Ok(result, "Inventory reconciliation check completed successfully."));
    }

    /// <summary>
    /// View recent inventory reconciliation run history (Admin only).
    /// </summary>
    /// <response code="200">List of reconciliation runs returned.</response>
    [HttpGet("reconcile/runs")]
    [Authorize(Policy = "CanReconcileInventory")]
    [ProducesResponseType(typeof(ApiResponse<List<ReconcileRunDto>>), 200)]
    public async Task<IActionResult> GetReconcileRuns()
    {
        var result = await _inventoryService.GetReconcileRunsAsync();
        return Ok(ApiResponse<List<ReconcileRunDto>>.Ok(result));
    }

    /// <summary>
    /// List batches that are currently expired in stock.
    /// </summary>
    [HttpGet("batches/expired")]
    [Authorize(Policy = "CanViewStock")]
    [ProducesResponseType(typeof(ApiResponse<List<MaterialBatchDto>>), 200)]
    public async Task<IActionResult> GetExpiredBatches()
    {
        var result = await _inventoryService.GetExpiredBatchesAsync();
        return Ok(ApiResponse<List<MaterialBatchDto>>.Ok(result));
    }

    /// <summary>
    /// List batches expiring within the specified days (default 7).
    /// </summary>
    [HttpGet("batches/expiring")]
    [Authorize(Policy = "CanViewStock")]
    [ProducesResponseType(typeof(ApiResponse<List<MaterialBatchDto>>), 200)]
    public async Task<IActionResult> GetExpiringBatches([FromQuery] int days = 7)
    {
        var result = await _inventoryService.GetExpiringBatchesAsync(days);
        return Ok(ApiResponse<List<MaterialBatchDto>>.Ok(result));
    }

    /// <summary>
    /// List all batches for a specific material.
    /// </summary>
    [HttpGet("materials/{materialId:guid}/batches")]
    [Authorize(Policy = "CanViewStock")]
    [ProducesResponseType(typeof(ApiResponse<List<MaterialBatchDto>>), 200)]
    public async Task<IActionResult> GetMaterialBatches(Guid materialId)
    {
        var result = await _inventoryService.GetMaterialBatchesAsync(materialId);
        return Ok(ApiResponse<List<MaterialBatchDto>>.Ok(result));
    }

    /// <summary>
    /// Release a batch from QUARANTINE to AVAILABLE (Manager/Admin only).
    /// </summary>
    [HttpPost("batches/{id:guid}/release")]
    [Authorize(Roles = "MANAGER,ADMIN")]
    [ProducesResponseType(typeof(ApiResponse<MaterialBatchDto>), 200)]
    public async Task<IActionResult> ReleaseBatch(Guid id, [FromBody] ReleaseBatchDto? dto)
    {
        var result = await _inventoryService.ReleaseBatchAsync(id, CurrentUserId, ClientIp);
        return Ok(ApiResponse<MaterialBatchDto>.Ok(result, "Batch successfully released from QUARANTINE to AVAILABLE."));
    }

    /// <summary>
    /// Dispose stock from a batch, creating a WASTAGE inventory transaction (Manager/Admin only).
    /// </summary>
    [HttpPost("batches/{id:guid}/dispose")]
    [Authorize(Roles = "MANAGER,ADMIN")]
    [ProducesResponseType(typeof(ApiResponse<MaterialBatchDto>), 200)]
    public async Task<IActionResult> DisposeBatch(Guid id, [FromBody] DisposeBatchDto dto)
    {
        var result = await _inventoryService.DisposeBatchAsync(id, dto.Quantity, dto.Reason, CurrentUserId, ClientIp);
        return Ok(ApiResponse<MaterialBatchDto>.Ok(result, "Batch stock successfully disposed with WASTAGE transaction logged."));
    }
}

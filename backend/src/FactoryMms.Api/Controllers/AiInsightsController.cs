using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Ai;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Inventory;
using FactoryMms.Application.Exceptions;
using FactoryMms.Application.Interfaces;
using FactoryMms.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Api.Controllers;

/// <summary>
/// Advisory AI Insights controller.
///
/// All responses from this controller are ADVISORY ONLY:
/// - This controller never writes to inventory_stock or inventory_transactions.
/// - It never creates, approves, or confirms any business transaction.
/// - The AI service being unavailable never blocks any core workflow.
/// - Every response body includes an advisory_note field.
/// </summary>
[ApiController]
[Route("api/v1/ai")]
[Authorize]
public class AiInsightsController : ControllerBase
{
    private readonly IAiInsightsClient _ai;
    private readonly AppDbContext _db;
    private readonly ILogger<AiInsightsController> _log;

    public AiInsightsController(
        IAiInsightsClient ai,
        AppDbContext db,
        ILogger<AiInsightsController> log)
    {
        _ai = ai;
        _db = db;
        _log = log;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // ─── Status ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Check AI service availability and capabilities.
    /// </summary>
    [HttpGet("status")]
    [Authorize(Roles = "ADMIN,MANAGER")]
    [ProducesResponseType(typeof(ApiResponse<AiStatusDto>), 200)]
    public async Task<IActionResult> GetStatus(CancellationToken ct)
    {
        var result = await _ai.GetStatusAsync(ct);
        return Ok(ApiResponse<AiStatusDto>.Ok(result,
            result.IsAvailable
                ? "AI service is online."
                : "AI service is currently unavailable. Core system functions are unaffected."));
    }

    // ─── Forecast ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Paginated list of advisory demand forecasts for all active materials.
    /// All data is fetched server-side from the database — no client data is trusted.
    /// Never modifies stock. Returns a graceful fallback if AI is unavailable.
    /// </summary>
    [HttpGet("forecast")]
    [Authorize(Roles = "ADMIN,MANAGER")]
    [ProducesResponseType(typeof(ApiResponse<AiForecastListResult>), 200)]
    public async Task<IActionResult> GetForecastList(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? search = null,
        [FromQuery] Guid? categoryId = null,
        [FromQuery] int forecastDays = 30,
        CancellationToken ct = default)
    {
        page     = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        forecastDays = Math.Clamp(forecastDays, 7, 365);

        // Build base query — all active materials, optional search + category filter
        var query = _db.Materials
            .AsNoTracking()
            .Include(m => m.Unit)
            .Include(m => m.InventoryStock)
            .Where(m => m.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(m => m.Name.Contains(search) || m.MaterialCode.Contains(search));

        if (categoryId.HasValue)
            query = query.Where(m => m.CategoryId == categoryId.Value);

        var totalCount = await query.CountAsync(ct);
        var materials  = await query
            .OrderBy(m => m.MaterialCode)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var cutoff = DateTime.UtcNow.AddDays(-365);
        var results = new List<AiForecastResponse>();

        foreach (var material in materials)
        {
            var txs = await _db.InventoryTransactions
                .AsNoTracking()
                .Where(t => t.MaterialId == material.Id && t.CreatedAt >= cutoff)
                .OrderBy(t => t.CreatedAt)
                .ToListAsync(ct);

            var history = txs.Select(t => new AiTransactionPoint
            {
                Date = t.CreatedAt.ToString("O"),
                TransactionType = t.TransactionType,
                Quantity = (double)t.Quantity,
                QuantityAfter = (double)t.QuantityAfter,
            }).ToList();

            if (!history.Any())
            {
                // Not enough history — return graceful fallback for this material
                results.Add(AiFallbacks.ForecastUnavailable(
                    material.Id.ToString(),
                    material.MaterialCode,
                    material.Unit?.Abbreviation ?? ""));
                continue;
            }

            var req = new AiForecastRequest
            {
                MaterialId       = material.Id.ToString(),
                MaterialCode     = material.MaterialCode,
                UnitAbbreviation = material.Unit?.Abbreviation ?? "",
                CurrentStock     = (double)(material.InventoryStock?.Quantity ?? 0m),
                MinimumStock     = (double)material.MinimumStock,
                History          = history,
                ForecastDays     = forecastDays,
            };

            var forecast = await _ai.GetForecastAsync(req, ct);
            results.Add(forecast);
        }

        var listResult = new AiForecastListResult
        {
            Page        = page,
            PageSize    = pageSize,
            TotalCount  = totalCount,
            TotalPages  = (int)Math.Ceiling(totalCount / (double)pageSize),
            Items       = results,
            AdvisoryNote = "[ADVISORY] Forecast data is statistical only and must not be used as the sole basis for procurement decisions.",
        };

        return Ok(ApiResponse<AiForecastListResult>.Ok(listResult,
            $"[ADVISORY] Returned {results.Count} forecast(s) for page {page} of {listResult.TotalPages}."));
    }

    /// <summary>
    /// Get an advisory demand forecast for a single material.
    /// Fetches transaction history from the database and forwards to the AI service.
    /// Never modifies stock. Returns a graceful fallback if AI is unavailable.
    /// </summary>
    [HttpGet("forecast/{materialId:guid}")]
    [Authorize(Roles = "ADMIN,MANAGER")]
    [ProducesResponseType(typeof(ApiResponse<AiForecastResponse>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetForecast(
        [FromRoute] Guid materialId,
        [FromQuery] int forecastDays = 30,
        CancellationToken ct = default)
    {
        // Load material info
        var material = await _db.Materials
            .AsNoTracking()
            .Include(m => m.Unit)
            .Include(m => m.InventoryStock)
            .FirstOrDefaultAsync(m => m.Id == materialId, ct);

        if (material is null)
            throw new NotFoundException("Material", materialId);

        // Load historical transactions (up to 365 days, newest first)
        var cutoff = DateTime.UtcNow.AddDays(-365);
        var txs = await _db.InventoryTransactions
            .AsNoTracking()
            .Where(t => t.MaterialId == materialId && t.CreatedAt >= cutoff)
            .OrderBy(t => t.CreatedAt)
            .ToListAsync(ct);

        var history = txs.Select(t => new AiTransactionPoint
        {
            Date = t.CreatedAt.ToString("O"),
            TransactionType = t.TransactionType,
            Quantity = (double)t.Quantity,
            QuantityAfter = (double)t.QuantityAfter,
        }).ToList();

        var req = new AiForecastRequest
        {
            MaterialId = material.Id.ToString(),
            MaterialCode = material.MaterialCode,
            UnitAbbreviation = material.Unit?.Abbreviation ?? "",
            CurrentStock = (double)(material.InventoryStock?.Quantity ?? 0m),
            MinimumStock = (double)material.MinimumStock,
            History = history,
            ForecastDays = Math.Clamp(forecastDays, 7, 365),
        };

        var result = await _ai.GetForecastAsync(req, ct);
        return Ok(ApiResponse<AiForecastResponse>.Ok(result, "[ADVISORY] " + result.AdvisoryNote));
    }

    // ─── Reorder Suggestions ──────────────────────────────────────────────────

    /// <summary>
    /// Get advisory reorder suggestions for all active materials.
    /// Computes 30-day average usage from the database and forwards to the AI service.
    /// Never modifies stock. Returns a graceful fallback if AI is unavailable.
    /// </summary>
    [HttpGet("reorder-suggestions")]
    [Authorize(Roles = "ADMIN,MANAGER")]
    [ProducesResponseType(typeof(ApiResponse<AiReorderSuggestionsResponse>), 200)]
    public async Task<IActionResult> GetReorderSuggestions(CancellationToken ct)
    {
        var cutoff30 = DateTime.UtcNow.AddDays(-30);

        // Load all active materials with stock + 30-day avg
        var materials = await _db.Materials
            .AsNoTracking()
            .Include(m => m.Unit)
            .Include(m => m.InventoryStock)
            .Where(m => m.IsActive)
            .ToListAsync(ct);

        var summaries = new List<AiMaterialSummary>();

        foreach (var m in materials)
        {
            // Per-material 30-day avg daily OUT — never cross-unit
            var totalOut30 = await _db.InventoryTransactions
                .AsNoTracking()
                .Where(t => t.MaterialId == m.Id
                         && t.TransactionType == "OUT"
                         && t.CreatedAt >= cutoff30)
                .SumAsync(t => (double?)t.Quantity, ct) ?? 0.0;

            var qty = (double)(m.InventoryStock?.Quantity ?? 0m);
            var status = StockStatus.Compute(
                m.InventoryStock?.Quantity ?? 0m,
                m.MinimumStock,
                m.MaximumStock);

            summaries.Add(new AiMaterialSummary
            {
                MaterialId = m.Id.ToString(),
                MaterialCode = m.MaterialCode,
                MaterialName = m.Name,
                UnitAbbreviation = m.Unit?.Abbreviation ?? "",
                CurrentStock = qty,
                MinimumStock = (double)m.MinimumStock,
                MaximumStock = m.MaximumStock.HasValue ? (double?)m.MaximumStock.Value : null,
                AvgDailyOut30d = Math.Round(totalOut30 / 30.0, 4),
                StockStatus = status,
            });
        }

        var req = new AiReorderSuggestionsRequest { Materials = summaries };
        var result = await _ai.GetReorderSuggestionsAsync(req, ct);
        return Ok(ApiResponse<AiReorderSuggestionsResponse>.Ok(result,
            "[ADVISORY] " + result.AdvisoryNote));
    }

    // ─── Anomalies ────────────────────────────────────────────────────────────

    /// <summary>
    /// Detect anomalies in a single material's transaction history.
    /// Strictly advisory. Never modifies any entity.
    /// </summary>
    [HttpGet("anomalies/{materialId:guid}")]
    [Authorize(Roles = "ADMIN,MANAGER")]
    [ProducesResponseType(typeof(ApiResponse<AiAnomalyResponse>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    public async Task<IActionResult> GetAnomalies(
        [FromRoute] Guid materialId,
        CancellationToken ct)
    {
        var material = await _db.Materials
            .AsNoTracking()
            .Include(m => m.Unit)
            .FirstOrDefaultAsync(m => m.Id == materialId, ct);

        if (material is null)
            throw new NotFoundException("Material", materialId);

        var cutoff = DateTime.UtcNow.AddDays(-180);
        var txs = await _db.InventoryTransactions
            .AsNoTracking()
            .Where(t => t.MaterialId == materialId && t.CreatedAt >= cutoff)
            .OrderBy(t => t.CreatedAt)
            .ToListAsync(ct);

        var history = txs.Select(t => new AiTransactionPoint
        {
            Date = t.CreatedAt.ToString("O"),
            TransactionType = t.TransactionType,
            Quantity = (double)t.Quantity,
            QuantityAfter = (double)t.QuantityAfter,
        }).ToList();

        var req = new AiAnomalyCheckRequest
        {
            MaterialId = material.Id.ToString(),
            MaterialCode = material.MaterialCode,
            MaterialName = material.Name,
            UnitAbbreviation = material.Unit?.Abbreviation ?? "",
            History = history,
        };

        var result = await _ai.GetAnomaliesAsync(req, ct);
        return Ok(ApiResponse<AiAnomalyResponse>.Ok(result, "[ADVISORY] " + result.AdvisoryNote));
    }

    /// <summary>
    /// Detect anomalies across all active materials (batch — latest 90-day window per material).
    /// Returns a list of materials with any anomalies detected.
    /// </summary>
    [HttpGet("anomalies")]
    [Authorize(Roles = "ADMIN,MANAGER")]
    [ProducesResponseType(typeof(ApiResponse<List<AiAnomalyResponse>>), 200)]
    public async Task<IActionResult> GetAllAnomalies(CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddDays(-90);
        var materials = await _db.Materials
            .AsNoTracking()
            .Include(m => m.Unit)
            .Where(m => m.IsActive)
            .ToListAsync(ct);

        var results = new List<AiAnomalyResponse>();

        foreach (var m in materials)
        {
            var txs = await _db.InventoryTransactions
                .AsNoTracking()
                .Where(t => t.MaterialId == m.Id && t.CreatedAt >= cutoff)
                .OrderBy(t => t.CreatedAt)
                .ToListAsync(ct);

            if (!txs.Any()) continue;

            var history = txs.Select(t => new AiTransactionPoint
            {
                Date = t.CreatedAt.ToString("O"),
                TransactionType = t.TransactionType,
                Quantity = (double)t.Quantity,
                QuantityAfter = (double)t.QuantityAfter,
            }).ToList();

            var req = new AiAnomalyCheckRequest
            {
                MaterialId = m.Id.ToString(),
                MaterialCode = m.MaterialCode,
                MaterialName = m.Name,
                UnitAbbreviation = m.Unit?.Abbreviation ?? "",
                History = history,
            };

            var anomaly = await _ai.GetAnomaliesAsync(req, ct);
            if (anomaly.AnomalyCount > 0 || anomaly.OverallRisk != "CLEAN")
                results.Add(anomaly);
        }

        return Ok(ApiResponse<List<AiAnomalyResponse>>.Ok(results,
            $"[ADVISORY] {results.Count} material(s) with anomalies detected. These are advisory findings only."));
    }

    // ─── Request Hint ─────────────────────────────────────────────────────────

    /// <summary>
    /// Get a real-time advisory hint for a pending IN/OUT request.
    /// Called when an employee is about to submit a request.
    /// NEVER blocks the request — purely informational.
    /// </summary>
    [HttpPost("request-hint")]
    [Authorize(Roles = "EMPLOYEE,CHECKER,MANAGER,ADMIN")]
    [ProducesResponseType(typeof(ApiResponse<AiRequestHintResponse>), 200)]
    public async Task<IActionResult> GetRequestHint(
        [FromBody] AiRequestHintInputDto body,
        CancellationToken ct)
    {
        // Load the request and its items from database — accept ONLY RequestId from client
        var matRequest = await _db.MaterialRequests
            .AsNoTracking()
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
                    .ThenInclude(m => m.Unit)
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
                    .ThenInclude(m => m.InventoryStock)
            .FirstOrDefaultAsync(r => r.Id == body.RequestId, ct);

        if (matRequest is null)
            throw new NotFoundException("MaterialRequest", body.RequestId.ToString());

        var firstItem = matRequest.RequestItems.FirstOrDefault();
        if (firstItem is null || firstItem.Material is null)
            throw new ArgumentException("Request contains no items for advisory evaluation.");

        var material = firstItem.Material;
        var requestType = matRequest.RequestType;
        var requestedQuantity = (double)(firstItem.ActualQuantity ?? firstItem.RequestedQuantity);

        // Get current pending quantities from DB (Phase 7 awareness)
        var pendingOut = (double)(await _db.RequestItems
            .AsNoTracking()
            .Where(i => i.MaterialId == material.Id
                     && i.Request.RequestType == "OUT"
                     && (i.Request.Status == "PENDING_CHECK" || i.Request.Status == "CHECKED"
                         || i.Request.Status == "PENDING_APPROVAL" || i.Request.Status == "APPROVED"
                         || i.Request.Status == "READY_FOR_GATE"))
            .SumAsync(i => (decimal?)(i.ActualQuantity ?? i.RequestedQuantity), ct) ?? 0m);

        var pendingIn = (double)(await _db.RequestItems
            .AsNoTracking()
            .Where(i => i.MaterialId == material.Id
                     && i.Request.RequestType == "IN"
                     && (i.Request.Status == "PENDING_CHECK" || i.Request.Status == "CHECKED"
                         || i.Request.Status == "PENDING_APPROVAL" || i.Request.Status == "APPROVED"
                         || i.Request.Status == "READY_FOR_GATE"))
            .SumAsync(i => (decimal?)(i.ActualQuantity ?? i.RequestedQuantity), ct) ?? 0m);

        // Compute 30-day avg daily OUT
        var cutoff30 = DateTime.UtcNow.AddDays(-30);
        var totalOut30 = (double)(await _db.InventoryTransactions
            .AsNoTracking()
            .Where(t => t.MaterialId == material.Id
                     && t.TransactionType == "OUT"
                     && t.CreatedAt >= cutoff30)
            .SumAsync(t => (decimal?)t.Quantity, ct) ?? 0m);
        var avgDailyOut = Math.Round(totalOut30 / 30.0, 4);

        var req = new AiRequestHintRequest
        {
            MaterialId = material.Id.ToString(),
            MaterialCode = material.MaterialCode,
            MaterialName = material.Name,
            UnitAbbreviation = material.Unit?.Abbreviation ?? "",
            RequestType = requestType,
            RequestedQuantity = requestedQuantity,
            CurrentStock = (double)(material.InventoryStock?.Quantity ?? 0m),
            MinimumStock = (double)material.MinimumStock,
            MaximumStock = material.MaximumStock.HasValue ? (double?)material.MaximumStock.Value : null,
            AvgDailyOut30d = avgDailyOut,
            PendingInQuantity = pendingIn,
            PendingOutQuantity = pendingOut,
        };

        var result = await _ai.GetRequestHintAsync(req, ct);
        return Ok(ApiResponse<AiRequestHintResponse>.Ok(result, "[ADVISORY] " + result.AdvisoryNote));
    }
}

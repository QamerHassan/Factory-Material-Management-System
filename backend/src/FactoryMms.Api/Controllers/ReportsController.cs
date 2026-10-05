using System;
using System.Text;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Reports;
using FactoryMms.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FactoryMms.Api.Controllers;

/// <summary>
/// Operational reports, analytics dashboards, and CSV export endpoints (Phase 8).
/// Accessible to Administrators and Managers. All endpoints are strictly read-only.
/// </summary>
[ApiController]
[Route("api/v1/[controller]")]
[Authorize(Roles = "ADMIN,Admin,MANAGER,Manager")]
public class ReportsController : ControllerBase
{
    private readonly IReportsService _reportsService;
    private readonly FactoryMms.Infrastructure.Services.IExportRateLimiter _exportRateLimiter;

    public ReportsController(
        IReportsService reportsService,
        FactoryMms.Infrastructure.Services.IExportRateLimiter exportRateLimiter)
    {
        _reportsService = reportsService;
        _exportRateLimiter = exportRateLimiter;
    }

    /// <summary>
    /// Dashboard summary analytics with request counts, inventory thresholds, and 7-day trend.
    /// </summary>
    [HttpGet("dashboard")]
    [ProducesResponseType(typeof(ApiResponse<DashboardSummaryDto>), 200)]
    public async Task<IActionResult> GetDashboardSummary()
    {
        var result = await _reportsService.GetDashboardSummaryAsync();
        return Ok(ApiResponse<DashboardSummaryDto>.Ok(result));
    }

    /// <summary>
    /// Paginated material movement report (IN / OUT / ADJUSTMENT).
    /// </summary>
    [HttpGet("movements")]
    [ProducesResponseType(typeof(ApiResponse<MovementReportResult>), 200)]
    public async Task<IActionResult> GetMovements([FromQuery] MovementReportFilterParams filter)
    {
        var result = await _reportsService.GetMovementReportAsync(filter);
        return Ok(ApiResponse<MovementReportResult>.Ok(result));
    }

    /// <summary>
    /// Current inventory stock snapshot report with status indicators.
    /// </summary>
    [HttpGet("stock")]
    [ProducesResponseType(typeof(ApiResponse<StockReportResult>), 200)]
    public async Task<IActionResult> GetStock([FromQuery] StockReportFilterParams? filter)
    {
        var result = await _reportsService.GetStockReportAsync(filter);
        return Ok(ApiResponse<StockReportResult>.Ok(result));
    }

    /// <summary>
    /// Paginated material request lifecycle summary report.
    /// </summary>
    [HttpGet("requests")]
    [ProducesResponseType(typeof(ApiResponse<RequestReportResult>), 200)]
    public async Task<IActionResult> GetRequests([FromQuery] RequestReportFilterParams filter)
    {
        var result = await _reportsService.GetRequestReportAsync(filter);
        return Ok(ApiResponse<RequestReportResult>.Ok(result));
    }

    /// <summary>
    /// Export material movements to CSV.
    /// </summary>
    [HttpGet("movements/export")]
    public async Task<IActionResult> ExportMovements([FromQuery] MovementReportFilterParams filter)
    {
        var clientKey = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            ?? HttpContext.Connection.RemoteIpAddress?.ToString()
            ?? "unknown";
        _exportRateLimiter.CheckRateLimit(clientKey);

        if (filter.From.HasValue && filter.To.HasValue && filter.To.Value < filter.From.Value)
        {
            return BadRequest(ApiResponse<string>.Fail("To date cannot be earlier than From date."));
        }

        const int MaxExportRows = 5000;
        filter.Page = 1;
        filter.PageSize = Math.Clamp(filter.PageSize <= 0 ? MaxExportRows : filter.PageSize, 1, MaxExportRows);
        var result = await _reportsService.GetMovementReportAsync(filter);

        var sb = new StringBuilder();
        sb.AppendLine("Seq,Date,Type,RequestNo,MaterialCode,MaterialName,Category,Quantity,Unit,Before,After,PerformedBy");

        foreach (var row in result.Items)
        {
            sb.AppendLine(string.Join(",",
                row.Seq,
                EscapeCsv(row.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss")),
                EscapeCsv(row.TransactionType),
                EscapeCsv(row.RequestNo),
                EscapeCsv(row.MaterialCode),
                EscapeCsv(row.MaterialName),
                EscapeCsv(row.CategoryName),
                row.Quantity,
                EscapeCsv(row.UnitAbbreviation),
                row.QuantityBefore,
                row.QuantityAfter,
                EscapeCsv(row.PerformedByName)
            ));
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        var fileName = $"movement-report-{DateTime.UtcNow:yyyyMMddHHmmss}.csv";
        return File(bytes, "text/csv", fileName);
    }

    /// <summary>
    /// Export inventory stock snapshot to CSV.
    /// </summary>
    [HttpGet("stock/export")]
    public async Task<IActionResult> ExportStock([FromQuery] StockReportFilterParams? filter)
    {
        var clientKey = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            ?? HttpContext.Connection.RemoteIpAddress?.ToString()
            ?? "unknown";
        _exportRateLimiter.CheckRateLimit(clientKey);

        var result = await _reportsService.GetStockReportAsync(filter);

        const int MaxExportRows = 5000;
        var items = result.Items.Take(MaxExportRows).ToList();

        var sb = new StringBuilder();
        sb.AppendLine("MaterialCode,MaterialName,Category,CurrentStock,Unit,MinStock,MaxStock,Status,LastMovement");

        foreach (var row in items)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsv(row.MaterialCode),
                EscapeCsv(row.MaterialName),
                EscapeCsv(row.CategoryName),
                row.CurrentStock,
                EscapeCsv(row.UnitAbbreviation),
                row.MinimumStock,
                row.MaximumStock.HasValue ? row.MaximumStock.Value.ToString() : "",
                EscapeCsv(row.StockStatus),
                EscapeCsv(row.LastMovementAt.ToString("yyyy-MM-dd HH:mm:ss"))
            ));
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        var fileName = $"stock-report-{DateTime.UtcNow:yyyyMMddHHmmss}.csv";
        return File(bytes, "text/csv", fileName);
    }

    /// <summary>
    /// Export requests report to CSV.
    /// </summary>
    [HttpGet("requests/export")]
    public async Task<IActionResult> ExportRequests([FromQuery] RequestReportFilterParams filter)
    {
        var clientKey = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            ?? HttpContext.Connection.RemoteIpAddress?.ToString()
            ?? "unknown";
        _exportRateLimiter.CheckRateLimit(clientKey);

        if (filter.From.HasValue && filter.To.HasValue && filter.To.Value < filter.From.Value)
        {
            return BadRequest(ApiResponse<string>.Fail("To date cannot be earlier than From date."));
        }

        const int MaxExportRows = 5000;
        filter.Page = 1;
        filter.PageSize = Math.Clamp(filter.PageSize <= 0 ? MaxExportRows : filter.PageSize, 1, MaxExportRows);
        var result = await _reportsService.GetRequestReportAsync(filter);

        var sb = new StringBuilder();
        sb.AppendLine("RequestNo,Type,Status,RequestedBy,MaterialName,RequestedQty,ActualQty,ConfirmedQty,RequestedAt,CompletedAt");

        foreach (var row in result.Items)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsv(row.RequestNo),
                EscapeCsv(row.RequestType),
                EscapeCsv(row.Status),
                EscapeCsv(row.RequestedByName),
                EscapeCsv(row.MaterialName),
                row.RequestedQty,
                row.ActualQty.HasValue ? row.ActualQty.Value.ToString() : "",
                row.ConfirmedQty.HasValue ? row.ConfirmedQty.Value.ToString() : "",
                EscapeCsv(row.RequestedAt.ToString("yyyy-MM-dd HH:mm:ss")),
                row.CompletedAt.HasValue ? EscapeCsv(row.CompletedAt.Value.ToString("yyyy-MM-dd HH:mm:ss")) : ""
            ));
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        var fileName = $"request-report-{DateTime.UtcNow:yyyyMMddHHmmss}.csv";
        return File(bytes, "text/csv", fileName);
    }

    /// <summary>
    /// Escapes CSV cells and prevents CSV formula injection.
    /// Prefixes cells starting with =, +, -, @, \t, \r with a single quote.
    /// </summary>
    public static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";

        // Formula injection mitigation: if starts with =, +, -, @, \t, \r, prefix with single quote
        if (value.StartsWith("=") || value.StartsWith("+") || value.StartsWith("-") || 
            value.StartsWith("@") || value.StartsWith("\t") || value.StartsWith("\r"))
        {
            value = "'" + value;
        }

        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r') || value.Contains(';'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }
}

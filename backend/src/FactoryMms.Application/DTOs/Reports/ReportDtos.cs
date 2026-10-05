using System;
using System.Collections.Generic;

namespace FactoryMms.Application.DTOs.Reports;

// ─── Audit Log ─────────────────────────────────────────────────────────────

public class AuditLogFilterParams
{
    public string? Action { get; set; }
    public string? EntityName { get; set; }
    public string? UserId { get; set; }   // GUID string filter
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class AuditLogDto
{
    public Guid Id { get; set; }
    public string Action { get; set; } = "";
    public string EntityName { get; set; } = "";
    public Guid? EntityId { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string? IpAddress { get; set; }
    public Guid? UserId { get; set; }
    public string? UserName { get; set; }
    public DateTime CreatedAt { get; set; }
}

// ─── Movement (IN/OUT) Report ────────────────────────────────────────────────

public class MovementReportFilterParams
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string? Type { get; set; }         // IN | OUT | ADJUSTMENT
    public string? CategoryId { get; set; }
    public string? MaterialId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}

public class MovementReportRow
{
    public Guid TransactionId { get; set; }
    public long Seq { get; set; }
    public string RequestNo { get; set; } = "";
    public string TransactionType { get; set; } = "";
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal QuantityBefore { get; set; }
    public decimal QuantityAfter { get; set; }
    public string PerformedByName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class MovementReportResult
{
    public List<MovementReportRow> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / (PageSize > 0 ? PageSize : 1));
    public int TotalInCount { get; set; }
    public int TotalOutCount { get; set; }
    public int TotalTransactions { get; set; }

    // Per-material quantity summaries (strictly NOT summed across different units)
    public decimal? FilteredMaterialTotalIn { get; set; }
    public decimal? FilteredMaterialTotalOut { get; set; }
    public string? FilteredMaterialUnit { get; set; }

    // Backward-compat aliases when single material filtered
    public decimal TotalIn => FilteredMaterialTotalIn ?? 0m;
    public decimal TotalOut => FilteredMaterialTotalOut ?? 0m;
}

// ─── Stock Snapshot Report ───────────────────────────────────────────────────

public class StockReportFilterParams
{
    public string? CategoryId { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }
}

public class StockReportRow
{
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public decimal CurrentStock { get; set; }
    public decimal MinimumStock { get; set; }
    public decimal? MaximumStock { get; set; }
    public string StockStatus { get; set; } = "";   // OUT_OF_STOCK | LOW | OK | OVERSTOCK (Phase 7 helper)
    public DateTime LastMovementAt { get; set; }
}

public class StockReportResult
{
    public List<StockReportRow> Items { get; set; } = new();
    public int TotalMaterials { get; set; }
    public int LowStockCount { get; set; }
    public int OutOfStockCount { get; set; }
    public int OverStockCount { get; set; }
    public DateTime GeneratedAt { get; set; }
}

// ─── Request Summary Report ──────────────────────────────────────────────────

public class RequestReportFilterParams
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string? Type { get; set; }      // IN | OUT
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}

public class RequestReportRow
{
    public string RequestNo { get; set; } = "";
    public string RequestType { get; set; } = "";
    public string Status { get; set; } = "";
    public string RequestedByName { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public decimal RequestedQty { get; set; }
    public decimal? ActualQty { get; set; }
    public decimal? ConfirmedQty { get; set; }
    public DateTime RequestedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public class RequestReportResult
{
    public List<RequestReportRow> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / (PageSize > 0 ? PageSize : 1));
    public int TotalIn { get; set; }
    public int TotalOut { get; set; }
    public int TotalCompleted { get; set; }
    public int TotalRejected { get; set; }
}

// ─── Dashboard Summary ───────────────────────────────────────────────────────

public class DashboardSummaryDto
{
    // Requests
    public int TotalRequestsToday { get; set; }
    public int TotalRequestsThisMonth { get; set; }
    public int PendingCheckCount { get; set; }
    public int PendingApprovalCount { get; set; }
    public int ReadyForGateCount { get; set; }
    public int CompletedToday { get; set; }
    public int RejectedToday { get; set; }

    // Inventory counts
    public int ActiveMaterials { get; set; }
    public int LowStockMaterials { get; set; }
    public int OutOfStockMaterials { get; set; }
    public int OverstockMaterials { get; set; }

    // Movements today: Movement counts (NEVER cross-unit quantity sums)
    public int MovementsTodayInCount { get; set; }
    public int MovementsTodayOutCount { get; set; }

    // Last 7-day daily activity (counts of movements)
    public List<DailyActivityPoint> Last7DaysActivity { get; set; } = new();
    public List<TopMaterialMovement> TopMaterialsThisMonth { get; set; } = new();
}

public class DailyActivityPoint
{
    public string Date { get; set; } = "";     // yyyy-MM-dd
    public int InCount { get; set; }
    public int OutCount { get; set; }
}

public class TopMaterialMovement
{
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public decimal TotalIn { get; set; }
    public decimal TotalOut { get; set; }
    public int MovementCount { get; set; }
}

using System;
using System.Collections.Generic;

namespace FactoryMms.Application.DTOs.Inventory;

// ─── Status Constants & Helper ───────────────────────────────────────────────
public static class StockStatus
{
    public const string OutOfStock = "OUT_OF_STOCK";
    public const string Low = "LOW";
    public const string Overstock = "OVERSTOCK";
    public const string Ok = "OK";

    public static string Compute(decimal quantity, decimal minimumStock, decimal? maximumStock)
    {
        if (quantity <= 0)
            return OutOfStock;
        if (minimumStock > 0 && quantity < minimumStock)
            return Low;
        if (maximumStock.HasValue && quantity > maximumStock.Value)
            return Overstock;
        return Ok;
    }
}

// ─── Summary KPI ─────────────────────────────────────────────────────────────
public class InventorySummaryDto
{
    public int ActiveMaterialsCount { get; set; }
    public int LowStockCount { get; set; }
    public int OutOfStockCount { get; set; }
    public int OverstockCount { get; set; }
    public int MovementsTodayInCount { get; set; }
    public int MovementsTodayOutCount { get; set; }
    public DateTime? LastMovementAt { get; set; }
}

// ─── Stock List & Filter ─────────────────────────────────────────────────────
public class StockFilterParams
{
    public string? Search { get; set; }
    public Guid? CategoryId { get; set; }
    public string? Status { get; set; } // OUT_OF_STOCK, LOW, OVERSTOCK, OK
    public bool IncludeInactive { get; set; } = false;
    public string SortBy { get; set; } = "materialCode"; // materialCode, name, quantity, status, lastMovementAt
    public bool SortDescending { get; set; } = false;
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class StockItemDto
{
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public Guid CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public Guid UnitId { get; set; }
    public string UnitName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public decimal QuantityOnHand { get; set; }
    public decimal ReservedQuantity { get; set; }
    public decimal AvailableQuantity { get; set; }
    public decimal MinimumStock { get; set; }
    public decimal? MaximumStock { get; set; }
    public string Status { get; set; } = StockStatus.Ok;
    public DateTime? LastMovementAt { get; set; }
    public decimal PendingOutQuantity { get; set; }
    public decimal PendingInQuantity { get; set; }
    public bool IsActive { get; set; }
}

// ─── Material Stock Detail & Charts ──────────────────────────────────────────
public class MaterialStockDetailDto
{
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public Guid CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public Guid UnitId { get; set; }
    public string UnitName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public decimal MinimumStock { get; set; }
    public decimal? MaximumStock { get; set; }
    public decimal QuantityOnHand { get; set; }
    public string Status { get; set; } = StockStatus.Ok;
    public List<MaterialMovementDto> LastMovements { get; set; } = new();
    public List<DailyMovementCountDto> DailyMovementCounts { get; set; } = new();
    public List<MaterialBatchDto> Batches { get; set; } = new();
}

public class MaterialMovementDto
{
    public Guid Id { get; set; }
    public long Seq { get; set; }
    public string TransactionType { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal QuantityBefore { get; set; }
    public decimal QuantityAfter { get; set; }
    public Guid? RequestId { get; set; }
    public string? RequestNo { get; set; }
    public Guid PerformedById { get; set; }
    public string PerformedByName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class DailyMovementCountDto
{
    public string Date { get; set; } = ""; // yyyy-MM-dd
    public int InCount { get; set; }
    public int OutCount { get; set; }
    public int AdjustmentCount { get; set; }
}

// ─── Single Material Ledger Statement ─────────────────────────────────────────
public class MaterialLedgerParams
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string? Type { get; set; } // IN, OUT, ADJUSTMENT
}

public class MaterialLedgerStatementDto
{
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal ClosingBalance { get; set; }
    public decimal TotalIn { get; set; }
    public decimal TotalOut { get; set; }
    public decimal TotalAdjustment { get; set; }
    public List<LedgerRowDto> Rows { get; set; } = new();
}

public class LedgerRowDto
{
    public Guid Id { get; set; }
    public long Seq { get; set; }
    public DateTime CreatedAt { get; set; }
    public string TransactionType { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal QuantityBefore { get; set; }
    public decimal QuantityAfter { get; set; }
    public decimal RunningBalance { get; set; }
    public Guid? RequestId { get; set; }
    public string? RequestNo { get; set; }
    public Guid PerformedById { get; set; }
    public string PerformedByName { get; set; } = "";
    public bool ChainBreak { get; set; }
    /// <summary>Status of the batch this transaction belongs to (e.g. AVAILABLE, LEGACY, EXPIRED).</summary>
    public string? BatchStatus { get; set; }
}

// ─── Global Ledger Transactions ───────────────────────────────────────────────
public class GlobalTransactionFilterParams
{
    public Guid? MaterialId { get; set; }
    public Guid? CategoryId { get; set; }
    public string? Type { get; set; } // IN, OUT, ADJUSTMENT
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string? RequestNo { get; set; }
    public Guid? PerformedBy { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class GlobalTransactionDto
{
    public Guid Id { get; set; }
    public long Seq { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public string TransactionType { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal QuantityBefore { get; set; }
    public decimal QuantityAfter { get; set; }
    public Guid? RequestId { get; set; }
    public string? RequestNo { get; set; }
    public Guid PerformedById { get; set; }
    public string PerformedByName { get; set; } = "";
}

public class UnitTotalDto
{
    public string UnitAbbreviation { get; set; } = "";
    public decimal TotalIn { get; set; }
    public decimal TotalOut { get; set; }
    public decimal TotalAdjustment { get; set; }
}

public class GlobalTransactionResultDto
{
    public List<GlobalTransactionDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling((double)TotalCount / PageSize) : 0;
    public int InCount { get; set; }
    public int OutCount { get; set; }
    public int AdjustmentCount { get; set; }
    public List<UnitTotalDto> UnitTotals { get; set; } = new();
}

// ─── Reconciliation DTOs ─────────────────────────────────────────────────────
public class ReconcileResultDto
{
    public int CheckedMaterials { get; set; }
    public int MismatchCount { get; set; }
    public string Status { get; set; } = "CLEAN"; // CLEAN | MISMATCHES
    public DateTime ReconciledAt { get; set; }
    public List<ReconcileProblemDto> Problems { get; set; } = new();
}

public class ReconcileProblemDto
{
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public decimal StockQuantity { get; set; }
    public decimal LedgerBalance { get; set; }
    public decimal Difference { get; set; }
    public string ProblemType { get; set; } = ""; // BALANCE_MISMATCH, CHAIN_BREAK, NEGATIVE_STOCK, MISSING_STOCK_ROW, ORPHAN_STOCK_ROW
    public string Description { get; set; } = "";
    public long? FirstBrokenSeq { get; set; }
}

public class ReconcileRunDto
{
    public Guid Id { get; set; }
    public DateTime RunAt { get; set; }
    public string RunBy { get; set; } = "";
    public string Status { get; set; } = ""; // CLEAN | MISMATCHES
    public int CheckedMaterials { get; set; }
    public int MismatchCount { get; set; }
}

// ─── Stock Adjustment DTOs ───────────────────────────────────────────────────
public class StockAdjustmentDto
{
    public Guid Id { get; set; }
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public string AdjustmentType { get; set; } = ""; // IN | OUT
    public decimal Quantity { get; set; }
    public string Reason { get; set; } = "";
    public string Status { get; set; } = ""; // PENDING | APPROVED | REJECTED
    public Guid CreatedBy { get; set; }
    public string CreatedByName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public Guid? DecidedBy { get; set; }
    public string? DecidedByName { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecisionRemarks { get; set; }
}

public class CreateAdjustmentDto
{
    public Guid MaterialId { get; set; }
    public string AdjustmentType { get; set; } = ""; // IN | OUT
    public decimal Quantity { get; set; }
    public string Reason { get; set; } = "";
}

public class DecideAdjustmentDto
{
    public string Action { get; set; } = ""; // APPROVED | REJECTED
    public string? Remarks { get; set; }
}

public class StockAdjustmentFilterParams
{
    public string? Status { get; set; } // PENDING, APPROVED, REJECTED
    public string? Type { get; set; }   // IN, OUT
    public Guid? MaterialId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

// ─── Material Batch DTOs ─────────────────────────────────────────────────────
public class MaterialBatchDto
{
    public Guid Id { get; set; }
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public string BatchNo { get; set; } = "";
    public string? SupplierBatchRef { get; set; }
    public string Status { get; set; } = "AVAILABLE"; // AVAILABLE, QUARANTINE, EXPIRED, DEPLETED, DISPOSED, LEGACY
    public DateTime? ManufacturedDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public decimal QuantityOnHand { get; set; }
    public decimal ReservedQuantity { get; set; }
    public decimal AvailableQuantity { get; set; }
    public Guid? StorageLocationId { get; set; }
    public string? StorageLocationName { get; set; }
    public string? StorageLocationCode { get; set; }
    public Guid? SourceRequestId { get; set; }
    public string? SourceRequestNo { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class DisposeBatchDto
{
    public decimal Quantity { get; set; }
    public string Reason { get; set; } = "";
}

public class ReleaseBatchDto
{
    public string? Remarks { get; set; }
}



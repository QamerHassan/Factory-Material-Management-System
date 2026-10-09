using System;
using System.Collections.Generic;

namespace FactoryMms.Application.DTOs.Gate;

// ─── Lookup DTOs ─────────────────────────────────────────────────────────────

public class GateLookupResponseDto
{
    public string RequestNo { get; set; } = "";
    public string Type { get; set; } = "";
    public string Status { get; set; } = "";
    public string AllowedAction { get; set; } = "NONE"; // CONFIRM_IN | CONFIRM_OUT | NONE
    public GateBlockReasonDto? BlockReason { get; set; }
    public int RowVersion { get; set; }

    // Full details populated only for READY_FOR_GATE and COMPLETED
    public Guid? RequestId { get; set; }
    public Guid? RequesterId { get; set; }
    public string? RequesterName { get; set; }
    public string? SupplierName { get; set; }
    public string? Destination { get; set; }
    public string? VehicleNumber { get; set; }
    public string? DriverName { get; set; }
    public string? Reason { get; set; }
    public DateTime? RequestedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public GateApprovalSummaryDto? ApprovalSummary { get; set; }
    public List<GateLookupItemDto>? Items { get; set; }
    public GateTransactionDetailDto? GateTransaction { get; set; }
}

public class GateBlockReasonDto
{
    public string Code { get; set; } = ""; // NOT_FOUND, NOT_READY, REJECTED, CANCELLED, ALREADY_COMPLETED
    public string Message { get; set; } = "";
}

public class GateApprovalSummaryDto
{
    public string ApproverName { get; set; } = "";
    public string Action { get; set; } = "";
    public string? Remarks { get; set; }
    public DateTime ApprovedAt { get; set; }
}

public class GateAllocatedBatchDto
{
    public Guid AllocationId { get; set; }
    public Guid BatchId { get; set; }
    public string BatchNo { get; set; } = "";
    public DateTime? ManufacturedDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public string? StorageLocationCode { get; set; }
    public string? StorageLocationName { get; set; }
    public decimal AllocatedQuantity { get; set; }
}

public class GateLookupItemDto
{
    public Guid RequestItemId { get; set; }
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public decimal RequestedQuantity { get; set; }
    public decimal ApprovedQuantity { get; set; } // ActualQuantity
    public decimal? ConfirmedQuantity { get; set; }
    public decimal? AvailableStock { get; set; } // for OUT
    public bool StockSufficient { get; set; } // for OUT: AvailableStock >= ApprovedQuantity
    public List<GateAllocatedBatchDto> AllocatedBatches { get; set; } = new();
}

public class GateTransactionDetailDto
{
    public Guid Id { get; set; }
    public string OperatorName { get; set; } = "";
    public string ScanMethod { get; set; } = "";
    public string? VehicleNumber { get; set; }
    public string? DriverName { get; set; }
    public DateTime ConfirmedAt { get; set; }
    public string? Remarks { get; set; }
}

// ─── Confirm Request DTO ─────────────────────────────────────────────────────

public class ConfirmGateDto
{
    public string RequestNo { get; set; } = "";
    public int RowVersion { get; set; }
    public string ScanMethod { get; set; } = "QR"; // QR | MANUAL
    public string? VehicleNumber { get; set; }
    public string? DriverName { get; set; }
    public string? Remarks { get; set; }
    public List<ConfirmGateItemDto> Items { get; set; } = new();
}

public class ConfirmGateItemDto
{
    public Guid RequestItemId { get; set; }
    public decimal ConfirmedQuantity { get; set; }
    public string? BatchNo { get; set; }
    public string? SupplierBatchRef { get; set; }
    public DateTime? ManufacturedDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public Guid? StorageLocationId { get; set; }
}

// ─── Confirm Response DTO ────────────────────────────────────────────────────

public class ConfirmGateResultDto
{
    public Guid RequestId { get; set; }
    public string RequestNo { get; set; } = "";
    public string RequestType { get; set; } = "";
    public string Status { get; set; } = "COMPLETED";
    public DateTime ConfirmedAt { get; set; }
    public string OperatorName { get; set; } = "";
    public string ScanMethod { get; set; } = "";
    public List<ConfirmedItemStockResultDto> ItemStockChanges { get; set; } = new();
}

public class ConfirmedItemStockResultDto
{
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public decimal ConfirmedQuantity { get; set; }
    public decimal StockBefore { get; set; }
    public decimal StockAfter { get; set; }
}

// ─── Ready Queue Filter & Item ───────────────────────────────────────────────

public class GateReadyFilterParams
{
    public string? RequestType { get; set; } // IN | OUT
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public class GateReadyItemDto
{
    public Guid RequestId { get; set; }
    public string RequestNo { get; set; } = "";
    public string RequestType { get; set; } = "";
    public string Status { get; set; } = "";
    public string RequesterName { get; set; } = "";
    public string? SupplierOrDestination { get; set; }
    public string? VehicleNumber { get; set; }
    public string? DriverName { get; set; }
    public int ItemCount { get; set; }
    public decimal TotalQuantity { get; set; }
    public DateTime ApprovedAt { get; set; }
    public int RowVersion { get; set; }
}

// ─── Gate History Filter & Item ──────────────────────────────────────────────

public class GateHistoryFilterParams
{
    public string? RequestType { get; set; } // IN | OUT
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public class GateHistoryItemDto
{
    public Guid GateTransactionId { get; set; }
    public Guid RequestId { get; set; }
    public string RequestNo { get; set; } = "";
    public string RequestType { get; set; } = "";
    public string ScanMethod { get; set; } = "";
    public string GateOperatorName { get; set; } = "";
    public string? VehicleNumber { get; set; }
    public string? DriverName { get; set; }
    public DateTime ConfirmedAt { get; set; }
    public string? Remarks { get; set; }
    public int ItemCount { get; set; }
    public decimal TotalConfirmedQuantity { get; set; }
}

// ─── Gate Summary ────────────────────────────────────────────────────────────

public class GateSummaryDto
{
    public int ReadyNowCount { get; set; }
    public int CompletedTodayInCount { get; set; }
    public int CompletedTodayOutCount { get; set; }
    public double AverageTimeToGateMinutes { get; set; }
}

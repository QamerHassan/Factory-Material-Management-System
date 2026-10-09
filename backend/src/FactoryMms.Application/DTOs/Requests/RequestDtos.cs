using System;
using System.Collections.Generic;

namespace FactoryMms.Application.DTOs.Requests;

// ─── Enums ───────────────────────────────────────────────────────────────────
public static class RequestStatus
{
    public const string Draft              = "DRAFT";
    public const string Submitted          = "SUBMITTED";
    public const string PendingCheck       = "PENDING_CHECK";
    public const string RejectedCheck      = "REJECTED_CHECK";
    public const string Checked            = "CHECKED";
    public const string PendingApproval    = "PENDING_APPROVAL";
    public const string RejectedApproval   = "REJECTED_APPROVAL";
    public const string Approved           = "APPROVED";
    public const string ReadyForGate       = "READY_FOR_GATE";
    public const string Completed          = "COMPLETED";
    public const string Cancelled          = "CANCELLED";
    public const string Expired            = "EXPIRED";
}

public static class RequestType
{
    public const string In  = "IN";
    public const string Out = "OUT";
}

// ─── Request Item DTOs ────────────────────────────────────────────────────────
public class RequestItemInputDto
{
    public Guid MaterialId { get; set; }
    public decimal RequestedQuantity { get; set; }
    public string? Remarks { get; set; }
}

public class RequestItemDto
{
    public Guid Id { get; set; }
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public decimal RequestedQuantity { get; set; }
    public decimal? ActualQuantity { get; set; }
    public decimal? ConfirmedQuantity { get; set; }
    public decimal? VarianceQuantity => ActualQuantity.HasValue ? ActualQuantity.Value - RequestedQuantity : null;
    public decimal? VariancePercent => ActualQuantity.HasValue && RequestedQuantity > 0 
        ? Math.Round(((ActualQuantity.Value - RequestedQuantity) / RequestedQuantity) * 100m, 2) 
        : null;
    public string? Remarks { get; set; }
    // OUT stock awareness
    public decimal? AvailableStock { get; set; }
    public bool StockWarning { get; set; }
}

public class InspectionDto
{
    public Guid Id { get; set; }
    public Guid RequestId { get; set; }
    public Guid CheckedBy { get; set; }
    public string CheckedByName { get; set; } = "";
    public string Result { get; set; } = "";
    public string? Remarks { get; set; }
    public DateTime CheckedAt { get; set; }
}

public class ApprovalDto
{
    public Guid Id { get; set; }
    public Guid RequestId { get; set; }
    public Guid ApprovedBy { get; set; }
    public string ApprovedByName { get; set; } = "";
    public string Action { get; set; } = "";
    public string? Remarks { get; set; }
    public DateTime CreatedAt { get; set; }
}

// ─── Status History ───────────────────────────────────────────────────────────
public class StatusHistoryDto
{
    public Guid Id { get; set; }
    public string? FromStatus { get; set; }
    public string ToStatus { get; set; } = "";
    public Guid? ChangedBy { get; set; }
    public string? ChangedByName { get; set; }
    public string? Comment { get; set; }
    public DateTime ChangedAt { get; set; }
}

// ─── Create / Edit ────────────────────────────────────────────────────────────
public class CreateRequestDto
{
    public string RequestType { get; set; } = "";          // IN | OUT
    public Guid? SupplierId { get; set; }
    public string? Destination { get; set; }
    public Guid? VehicleId { get; set; }
    public Guid? DriverId { get; set; }
    public string? Reason { get; set; }
    public List<RequestItemInputDto> Items { get; set; } = new();
}

public class UpdateRequestDto
{
    public Guid? SupplierId { get; set; }
    public string? Destination { get; set; }
    public Guid? VehicleId { get; set; }
    public Guid? DriverId { get; set; }
    public string? Reason { get; set; }
    public List<RequestItemInputDto> Items { get; set; } = new();
}

public class CancelRequestDto
{
    public string Reason { get; set; } = "";
}

public class ResubmitRequestDto
{
    public string? Reason { get; set; }
    public List<RequestItemInputDto>? Items { get; set; }
}

public class GateVarianceItemDto
{
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public decimal CheckerQuantity { get; set; }
    public decimal GateQuantity { get; set; }
    public decimal VariancePercent { get; set; }
    public decimal AllowedTolerancePercent { get; set; }
}

public class GateVarianceResultDto
{
    public string Error { get; set; } = "Gate variance exceeds allowed tolerance";
    public string RequestStatus { get; set; } = "PENDING_APPROVAL";
    public string Message { get; set; } = "Request has been reverted to PENDING_APPROVAL and sent back to manager for re-approval.";
    public List<GateVarianceItemDto> Variances { get; set; } = new();
}

// ─── Full response ────────────────────────────────────────────────────────────
public class MaterialRequestDto
{
    public Guid Id { get; set; }
    public string RequestNo { get; set; } = "";
    public string RequestType { get; set; } = "";
    public string Status { get; set; } = "";
    public Guid RequestedBy { get; set; }
    public string RequestedByName { get; set; } = "";

    // Header fields
    public Guid? SupplierId { get; set; }
    public string? SupplierName { get; set; }
    public Guid? VehicleId { get; set; }
    public string? VehicleNumber { get; set; }
    public Guid? DriverId { get; set; }
    public string? DriverName { get; set; }
    public string? Destination { get; set; }
    public string? Reason { get; set; }

    // Timestamps
    public DateTime RequestedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public string? GateVarianceRemarks { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Items
    public List<RequestItemDto> Items { get; set; } = new();

    // Timeline
    public List<StatusHistoryDto> StatusHistory { get; set; } = new();

    // QR (Phase 6 will render the image; for now just the value)
    public string? QrValue { get; set; }

    // Concurrency
    public int RowVersion { get; set; }

    // Phase 4: Inspection details
    public InspectionDto? Inspection { get; set; }

    // Phase 5: Approval details
    public ApprovalDto? Approval { get; set; }

    // Phase 6: Gate details
    public GateDto? Gate { get; set; }
}

public class GateDto
{
    public Guid Id { get; set; }
    public Guid RequestId { get; set; }
    public Guid GateOperatorId { get; set; }
    public string GateOperatorName { get; set; } = "";
    public string GateAction { get; set; } = "";
    public string? ScanMethod { get; set; }
    public string? VehicleNumber { get; set; }
    public string? DriverName { get; set; }
    public DateTime ConfirmedAt { get; set; }
    public string? Remarks { get; set; }
}

// ─── List / Pagination ────────────────────────────────────────────────────────
public class RequestFilterParams
{
    public string? Type { get; set; }
    public string? Status { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public Guid? MaterialId { get; set; }
    public string? Search { get; set; }  // request_no search
    public bool Mine { get; set; } = false;
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string SortBy { get; set; } = "requestedAt";
    public bool SortDescending { get; set; } = true;
}

public class RequestSummaryDto
{
    public int Draft { get; set; }
    public int Submitted { get; set; }
    public int PendingCheck { get; set; }
    public int Checked { get; set; }
    public int PendingApproval { get; set; }
    public int Approved { get; set; }
    public int ReadyForGate { get; set; }
    public int Completed { get; set; }
    public int Cancelled { get; set; }
    public int Expired { get; set; }
    public int RejectedCheck { get; set; }
    public int RejectedApproval { get; set; }
    public int TotalIn { get; set; }
    public int TotalOut { get; set; }
}

// ─── Notification DTOs ───────────────────────────────────────────────────────
public class NotificationDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? NotificationType { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}

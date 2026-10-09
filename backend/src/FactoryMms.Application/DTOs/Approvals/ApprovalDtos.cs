using System;
using System.Collections.Generic;
using FactoryMms.Application.DTOs.Requests;

namespace FactoryMms.Application.DTOs.Approvals;

public class PendingApprovalDto
{
    public Guid Id { get; set; }
    public string RequestNo { get; set; } = "";
    public string RequestType { get; set; } = "";
    public Guid RequestedBy { get; set; }
    public string RequestedByName { get; set; } = "";
    public DateTime? SubmittedAt { get; set; }
    public DateTime? CheckedAt { get; set; }
    public Guid? CheckedBy { get; set; }
    public string? CheckedByName { get; set; }
    public string? InspectionResult { get; set; }
    public string? InspectionRemarks { get; set; }
    public int ItemCount { get; set; }
    public bool HasVariance { get; set; }
    public decimal TotalVarianceQty { get; set; }
    public string WaitingDuration { get; set; } = "";
    public double WaitingMinutes { get; set; }
    public string? SupplierName { get; set; }
    public string? Destination { get; set; }
    public string? VehicleNumber { get; set; }
    public string? DriverName { get; set; }
    public string? Reason { get; set; }
    public int RowVersion { get; set; }
}

public class ApprovalItemDto
{
    public Guid Id { get; set; }
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public decimal RequestedQuantity { get; set; }
    public decimal? ActualQuantity { get; set; }
    public decimal? VarianceQuantity => ActualQuantity.HasValue ? ActualQuantity.Value - RequestedQuantity : null;
    public decimal? VariancePercent => ActualQuantity.HasValue && RequestedQuantity > 0
        ? Math.Round(((ActualQuantity.Value - RequestedQuantity) / RequestedQuantity) * 100m, 2)
        : null;
    public string? Remarks { get; set; }
    public decimal? AvailableStock { get; set; }
    public bool StockWarning { get; set; }
}

public class ApprovalDetailDto
{
    public Guid Id { get; set; }
    public string RequestNo { get; set; } = "";
    public string RequestType { get; set; } = "";
    public string Status { get; set; } = "";
    public Guid RequestedBy { get; set; }
    public string RequestedByName { get; set; } = "";
    public DateTime RequestedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string? SupplierName { get; set; }
    public string? Destination { get; set; }
    public string? VehicleNumber { get; set; }
    public string? DriverName { get; set; }
    public string? Reason { get; set; }
    public string? GateVarianceRemarks { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public int RowVersion { get; set; }
    public bool HasVariance { get; set; }
    public decimal TotalVarianceQty { get; set; }
    public List<ApprovalItemDto> Items { get; set; } = new();
    public InspectionDto? Inspection { get; set; }
    public ApprovalDto? Approval { get; set; }
    public List<StatusHistoryDto> StatusHistory { get; set; } = new();
}

public class SubmitApprovalDto
{
    public string Action { get; set; } = ""; // APPROVED | REJECTED
    public string? Remarks { get; set; }
    public int RowVersion { get; set; }
    public string? OverrideReason { get; set; }
}

public class ApprovalHistoryItemDto
{
    public Guid Id { get; set; }
    public Guid RequestId { get; set; }
    public string RequestNo { get; set; } = "";
    public string RequestType { get; set; } = "";
    public string RequestedByName { get; set; } = "";
    public Guid ApprovedBy { get; set; }
    public string ApprovedByName { get; set; } = "";
    public string Action { get; set; } = "";
    public string? Remarks { get; set; }
    public DateTime CreatedAt { get; set; }
    public int ItemCount { get; set; }
    public bool HasVariance { get; set; }
}

public class ApprovalSummaryDto
{
    public int PendingCount { get; set; }
    public int ApprovedToday { get; set; }
    public int RejectedToday { get; set; }
    public double OldestPendingMinutes { get; set; }
    public double AvgWaitMinutes { get; set; }
}

public class PendingApprovalFilterParams
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Search { get; set; }
    public string? Type { get; set; }
    public bool? HasVariance { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}

public class ApprovalHistoryFilterParams
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Search { get; set; }
    public string? Action { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}

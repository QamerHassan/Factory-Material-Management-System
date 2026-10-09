using System;
using System.Collections.Generic;

namespace FactoryMms.Application.DTOs.Checks;

public class PendingCheckDto
{
    public Guid Id { get; set; }
    public string RequestNo { get; set; } = "";
    public string RequestType { get; set; } = "";
    public Guid RequestedBy { get; set; }
    public string RequestedByName { get; set; } = "";
    public DateTime? SubmittedAt { get; set; }
    public string WaitingDuration { get; set; } = "";
    public double WaitingMinutes { get; set; }
    public int ItemCount { get; set; }
    public string? SupplierName { get; set; }
    public string? Destination { get; set; }
    public string? VehicleNumber { get; set; }
    public string? DriverName { get; set; }
}

public class CheckDetailDto
{
    public Guid Id { get; set; }
    public string RequestNo { get; set; } = "";
    public string RequestType { get; set; } = "";
    public string Status { get; set; } = "";
    public Guid RequestedBy { get; set; }
    public string RequestedByName { get; set; } = "";
    public Guid? SupplierId { get; set; }
    public string? SupplierName { get; set; }
    public string? Destination { get; set; }
    public Guid? VehicleId { get; set; }
    public string? VehicleNumber { get; set; }
    public Guid? DriverId { get; set; }
    public string? DriverName { get; set; }
    public string? Reason { get; set; }
    public DateTime RequestedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public int RowVersion { get; set; }
    public List<CheckDetailItemDto> Items { get; set; } = new();
    public InspectionDetailDto? Inspection { get; set; }
}

public class CheckDetailItemDto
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
    public bool IsPerishable { get; set; }
    public string StorageType { get; set; } = "DRY";
    public int? ShelfLifeDays { get; set; }
}

public class InspectionDetailDto
{
    public Guid Id { get; set; }
    public Guid RequestId { get; set; }
    public Guid CheckedBy { get; set; }
    public string CheckedByName { get; set; } = "";
    public string Result { get; set; } = "";
    public string? Remarks { get; set; }
    public DateTime CheckedAt { get; set; }
}

public class SubmitInspectionDto
{
    public string Result { get; set; } = ""; // ACCEPTED | REJECTED | QUARANTINE
    public string? Remarks { get; set; }
    public List<CheckItemInputDto> Items { get; set; } = new();
}

public class CheckItemInputDto
{
    public Guid RequestItemId { get; set; }
    public decimal? ActualQuantity { get; set; }
    public string? Remarks { get; set; }

    // Quality checklist
    public bool? PackagingIntact { get; set; } = true;
    public bool? SmellAppearanceOk { get; set; } = true;
    public bool? LabelLegible { get; set; } = true;
    public decimal? TemperatureCelsius { get; set; }

    // Batch & expiry metadata
    public string? BatchNo { get; set; }
    public string? SupplierBatchRef { get; set; }
    public DateTime? ManufacturedDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public Guid? StorageLocationId { get; set; }
}

public class InspectionHistoryDto
{
    public Guid Id { get; set; }
    public Guid RequestId { get; set; }
    public string RequestNo { get; set; } = "";
    public string RequestType { get; set; } = "";
    public string RequestedByName { get; set; } = "";
    public string Result { get; set; } = "";
    public string? Remarks { get; set; }
    public DateTime CheckedAt { get; set; }
    public int ItemCount { get; set; }
}

public class CheckSummaryDto
{
    public int PendingNow { get; set; }
    public int AcceptedToday { get; set; }
    public int RejectedToday { get; set; }
    public string AverageWaitingTime { get; set; } = "0m";
}

public class PendingCheckFilterParams
{
    public string? Type { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class InspectionHistoryFilterParams
{
    public string? Result { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

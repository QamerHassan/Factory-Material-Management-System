using System;
using System.Collections.Generic;

namespace FactoryMms.Application.DTOs.ProductionOrders;

public class CreateProductionOrderDto
{
    public Guid RecipeId { get; set; }
    public decimal PlannedOutputQuantity { get; set; }
    public DateTime PlannedDate { get; set; }
    public string? Remarks { get; set; }
}

public class TransitionOrderDto
{
    public string? Remarks { get; set; }
}

public class RejectOrderDto
{
    public string Reason { get; set; } = null!;
}

public class ProductionOrderBatchAllocationDto
{
    public Guid Id { get; set; }
    public Guid? RecipeLineId { get; set; }
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public Guid BatchId { get; set; }
    public string BatchNo { get; set; } = "";
    public Guid? LocationId { get; set; }
    public string? LocationCode { get; set; }
    public decimal Quantity { get; set; }
    public string UnitAbbreviation { get; set; } = "";
    public DateTime? ExpiryDate { get; set; }
    public string Status { get; set; } = "ACTIVE";
    public DateTime AllocatedAt { get; set; }
}

public class ProductionOrderStatusHistoryDto
{
    public Guid Id { get; set; }
    public string FromStatus { get; set; } = "";
    public string ToStatus { get; set; } = "";
    public Guid? ChangedById { get; set; }
    public string? ChangedByName { get; set; }
    public DateTime ChangedAt { get; set; }
    public string? Remarks { get; set; }
}

public class ProductionOrderDto
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; } = "";
    public Guid RecipeId { get; set; }
    public string RecipeName { get; set; } = "";
    public int RecipeVersion { get; set; }
    public Guid ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string OutputUnitAbbreviation { get; set; } = "";
    public decimal PlannedOutputQuantity { get; set; }
    public DateTime PlannedDate { get; set; }
    public string Status { get; set; } = "";
    public Guid CreatedById { get; set; }
    public string CreatedByName { get; set; } = "";
    public Guid? ApprovedById { get; set; }
    public string? ApprovedByName { get; set; }
    public Guid? StartedById { get; set; }
    public string? StartedByName { get; set; }
    public string? Remarks { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateTime? RejectedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<ProductionOrderBatchAllocationDto> Allocations { get; set; } = new();
    public List<ProductionOrderStatusHistoryDto> StatusHistories { get; set; } = new();
}

public class ProductionOrderFilterParams
{
    public string? Status { get; set; }
    public Guid? RecipeId { get; set; }
    public Guid? ProductId { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

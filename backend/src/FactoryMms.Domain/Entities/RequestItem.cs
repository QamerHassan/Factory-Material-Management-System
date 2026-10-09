using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

public partial class RequestItem
{
    public Guid Id { get; set; }

    public Guid RequestId { get; set; }

    public Guid MaterialId { get; set; }

    public decimal RequestedQuantity { get; set; }

    public decimal? ActualQuantity { get; set; }

    public decimal? ConfirmedQuantity { get; set; }

    public string? Remarks { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Material Material { get; set; } = null!;

    public virtual MaterialRequest Request { get; set; } = null!;

    /// <summary>FEFO batch reservations for this item (OUT requests only).</summary>
    public virtual ICollection<RequestItemBatchAllocation> BatchAllocations { get; set; } = new List<RequestItemBatchAllocation>();
}


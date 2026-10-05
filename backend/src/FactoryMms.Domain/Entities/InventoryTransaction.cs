using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

public partial class InventoryTransaction
{
    public Guid Id { get; set; }

    public long Seq { get; set; }

    public Guid MaterialId { get; set; }

    public Guid? RequestId { get; set; }

    public string TransactionType { get; set; } = null!;

    public decimal Quantity { get; set; }

    public decimal QuantityBefore { get; set; }

    public decimal QuantityAfter { get; set; }

    public Guid PerformedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Material Material { get; set; } = null!;

    public virtual User PerformedByNavigation { get; set; } = null!;

    public virtual MaterialRequest? Request { get; set; }
}


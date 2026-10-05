using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

public partial class InventoryStock
{
    public Guid Id { get; set; }

    public Guid MaterialId { get; set; }

    public decimal Quantity { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual Material Material { get; set; } = null!;
}


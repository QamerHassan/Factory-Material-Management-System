using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

public partial class Material
{
    public Guid Id { get; set; }

    public string MaterialCode { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public Guid CategoryId { get; set; }

    public Guid UnitId { get; set; }

    public decimal MinimumStock { get; set; }

    public decimal? MaximumStock { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual MaterialCategory Category { get; set; } = null!;

    public virtual InventoryStock? InventoryStock { get; set; }

    public virtual ICollection<InventoryTransaction> InventoryTransactions { get; set; } = new List<InventoryTransaction>();

    public virtual ICollection<RequestItem> RequestItems { get; set; } = new List<RequestItem>();

    public virtual Unit Unit { get; set; } = null!;
}


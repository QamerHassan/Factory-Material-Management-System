using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

public partial class MaterialCategory
{
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<Material> Materials { get; set; } = new List<Material>();
}


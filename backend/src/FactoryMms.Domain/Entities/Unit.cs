using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

public partial class Unit
{
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;

    public string Abbreviation { get; set; } = null!;

    public string UnitType { get; set; } = "COUNTED";

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<Material> Materials { get; set; } = new List<Material>();
}


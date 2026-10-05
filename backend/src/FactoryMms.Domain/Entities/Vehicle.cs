using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

public partial class Vehicle
{
    public Guid Id { get; set; }

    public string VehicleNumber { get; set; } = null!;

    public string? VehicleType { get; set; }

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<MaterialRequest> MaterialRequests { get; set; } = new List<MaterialRequest>();
}


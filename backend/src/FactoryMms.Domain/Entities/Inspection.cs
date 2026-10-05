using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

public partial class Inspection
{
    public Guid Id { get; set; }

    public Guid RequestId { get; set; }

    public Guid CheckedBy { get; set; }

    public string Result { get; set; } = null!;

    public string? Remarks { get; set; }

    public DateTime CheckedAt { get; set; }

    public virtual User CheckedByNavigation { get; set; } = null!;

    public virtual MaterialRequest Request { get; set; } = null!;
}


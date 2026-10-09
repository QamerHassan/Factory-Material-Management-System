using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

public partial class QrCode
{
    public Guid Id { get; set; }

    public Guid RequestId { get; set; }

    public string QrValue { get; set; } = null!;

    public bool IsActive { get; set; }

    public string? TokenNonce { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual MaterialRequest Request { get; set; } = null!;
}


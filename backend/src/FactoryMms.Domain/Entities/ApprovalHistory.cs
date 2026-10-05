using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

public partial class ApprovalHistory
{
    public Guid Id { get; set; }

    public Guid RequestId { get; set; }

    public Guid ApprovedBy { get; set; }

    public string Action { get; set; } = null!;

    public string? Remarks { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual User ApprovedByNavigation { get; set; } = null!;

    public virtual MaterialRequest Request { get; set; } = null!;
}


using System;

namespace FactoryMms.Domain.Entities;

public class RequestStatusHistory
{
    public Guid Id { get; set; }
    public Guid RequestId { get; set; }
    public string? FromStatus { get; set; }
    public string ToStatus { get; set; } = null!;
    public Guid? ChangedBy { get; set; }
    public string? Comment { get; set; }
    public DateTime ChangedAt { get; set; }

    // Navigation
    public virtual MaterialRequest Request { get; set; } = null!;
    public virtual User? ChangedByNavigation { get; set; }
}

using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

public partial class MaterialRequest
{
    public Guid Id { get; set; }

    public string RequestNo { get; set; } = null!;

    public string RequestType { get; set; } = null!;

    public Guid RequestedBy { get; set; }

    public Guid? SupplierId { get; set; }

    public Guid? VehicleId { get; set; }

    public Guid? DriverId { get; set; }

    public string? Destination { get; set; }

    public string? Reason { get; set; }

    public string Status { get; set; } = null!;

    public DateTime RequestedAt { get; set; }

    public DateTime? SubmittedAt { get; set; }

    public DateTime? CompletedAt { get; set; }
    
    public DateTime? ExpiresAt { get; set; }

    public string? GateVarianceRemarks { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    /// <summary>Optimistic concurrency token — incremented by the state machine on every transition.</summary>
    public int RowVersion { get; set; }

    public virtual ICollection<ApprovalHistory> ApprovalHistories { get; set; } = new List<ApprovalHistory>();

    public virtual Driver? Driver { get; set; }

    public virtual GateTransaction? GateTransaction { get; set; }

    public virtual Inspection? Inspection { get; set; }

    public virtual ICollection<InventoryTransaction> InventoryTransactions { get; set; } = new List<InventoryTransaction>();

    public virtual QrCode? QrCode { get; set; }

    public virtual ICollection<RequestItem> RequestItems { get; set; } = new List<RequestItem>();

    public virtual User RequestedByNavigation { get; set; } = null!;

    public virtual Supplier? Supplier { get; set; }

    public virtual Vehicle? Vehicle { get; set; }

    public virtual ICollection<RequestStatusHistory> StatusHistories { get; set; } = new List<RequestStatusHistory>();
}



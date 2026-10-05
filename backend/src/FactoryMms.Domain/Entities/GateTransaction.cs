using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

public partial class GateTransaction
{
    public Guid Id { get; set; }

    public Guid RequestId { get; set; }

    public Guid GateOperatorId { get; set; }

    public string GateAction { get; set; } = null!;

    public string? ScanMethod { get; set; }

    public string? VehicleNumber { get; set; }

    public string? DriverName { get; set; }

    public DateTime ConfirmedAt { get; set; }

    public string? Remarks { get; set; }

    public virtual User GateOperator { get; set; } = null!;

    public virtual MaterialRequest Request { get; set; } = null!;
}


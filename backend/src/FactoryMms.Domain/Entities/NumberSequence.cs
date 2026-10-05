using System;

namespace FactoryMms.Domain.Entities;

public class NumberSequence
{
    public string Name { get; set; } = null!;
    public long LastValue { get; set; }
    public DateTime UpdatedAt { get; set; }
}

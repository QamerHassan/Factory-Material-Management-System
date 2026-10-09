using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

/// <summary>
/// Represents a customer or destination used in OUT material requests.
/// Examples: retail shops, distributors, and event orders for a Sweets &amp; Bakery factory.
/// </summary>
public class Customer
{
    public Guid Id { get; set; }

    /// <summary>Unique short code for this customer, e.g. "CUST-001".</summary>
    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    /// <summary>
    /// RETAIL_SHOP | DISTRIBUTOR | EVENT_ORDER
    /// </summary>
    public string CustomerType { get; set; } = "RETAIL_SHOP";

    public string? ContactPerson { get; set; }

    public string? Phone { get; set; }

    public string? Email { get; set; }

    public string? Address { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

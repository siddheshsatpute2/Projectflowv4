namespace ProjectFlow.Infrastructure.Models;

/// <summary>A supplier / vendor: company details, contact, commercial terms and approval status.</summary>
public class Vendor
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Gstin { get; set; }
    public string? Pan { get; set; }
    public string? ContactPerson { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? AddressLine { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Country { get; set; }
    public string? PostalCode { get; set; }

    /// <summary>Bank details — only returned to users allowed to approve vendors.</summary>
    public string? BankDetails { get; set; }

    public string? PaymentTerms { get; set; }
    public string Currency { get; set; } = "INR";
    public string Category { get; set; } = "General";

    /// <summary>Rating 0–5.</summary>
    public decimal Rating { get; set; }

    /// <summary>Pending | Approved | Rejected | Inactive</summary>
    public string Status { get; set; } = "Pending";

    public bool IsDeleted { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

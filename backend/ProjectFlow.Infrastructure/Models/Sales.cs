namespace ProjectFlow.Infrastructure.Models;

public class PurchaseOrder
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid CustomerId { get; set; }
    public string PoNumber { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public string? BuyerName { get; set; }
    public string? CustomerRepresentative { get; set; }
    public string Currency { get; set; } = "INR";
    public decimal Quantity { get; set; }
    public DateTime PoDate { get; set; }
    public DateTime? DeliveryDate { get; set; }
    public decimal Value { get; set; }
    public string? Terms { get; set; }
    public string? Remarks { get; set; }
    /// <summary>Pending | Confirmed | Cancelled</summary>
    public string ConfirmationStatus { get; set; } = "Pending";
    public int CurrentRevision { get; set; } = 1;
    /// <summary>Draft | PendingApproval | Approved | Rejected</summary>
    public string ApprovalStatus { get; set; } = "Draft";
    public bool IsDeleted { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Immutable snapshot of a purchase order revision. Once written it is never edited.</summary>
public class PurchaseOrderRevision
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public int RevisionNumber { get; set; }
    public string SnapshotJson { get; set; } = "{}";
    public string? ChangeSummary { get; set; }
    public string? AttachmentFileName { get; set; }
    public string? AttachmentPath { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>One line of a purchase order: item, quantity, unit price, delivery date.</summary>
public class PurchaseOrderLine
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public int LineNumber { get; set; }
    public string ItemCode { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "Nos";
    public decimal UnitPrice { get; set; }
    public decimal Total { get; set; }
    public DateTime? DeliveryDate { get; set; }
    public string? Revision { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

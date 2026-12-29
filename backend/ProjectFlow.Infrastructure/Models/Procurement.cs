namespace ProjectFlow.Infrastructure.Models;

/// <summary>Purchase requisition raised for a project, with its lines and approval state.</summary>
public class PurchaseRequisition
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public string Number { get; set; } = "";
    public DateTime? RequiredByDate { get; set; }
    /// <summary>Draft | Submitted | Approved | Rejected</summary>
    public string Status { get; set; } = "Draft";
    public string? Remarks { get; set; }
    public Guid RequestedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
}

public class RequisitionLine
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid RequisitionId { get; set; }
    public int LineNumber { get; set; }
    public string ItemCode { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "Nos";
    public decimal EstimatedPrice { get; set; }
}

/// <summary>Request for quotation sent to vendors for a requisition.</summary>
public class RequestForQuotation
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid? RequisitionId { get; set; }
    public string Number { get; set; } = "";
    public string Title { get; set; } = "";
    public DateTime? DueDate { get; set; }
    /// <summary>Open | Awarded</summary>
    public string Status { get; set; } = "Open";
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>One vendor's quotation against an RFQ.</summary>
public class SupplierQuotation
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid RfqId { get; set; }
    public Guid VendorId { get; set; }
    public decimal Amount { get; set; }
    public int? DeliveryDays { get; set; }
    public DateTime? ValidUntil { get; set; }
    public string? Notes { get; set; }
    /// <summary>Received | Selected | Rejected</summary>
    public string Status { get; set; } = "Received";
    public DateTime ReceivedAtUtc { get; set; }
}

/// <summary>Goods receipt note — materials received against a purchase order.</summary>
public class GoodsReceiptNote
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid? PurchaseOrderId { get; set; }
    public string Number { get; set; } = "";
    public DateTime ReceivedDate { get; set; }
    public string? Remarks { get; set; }
    public Guid ReceivedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

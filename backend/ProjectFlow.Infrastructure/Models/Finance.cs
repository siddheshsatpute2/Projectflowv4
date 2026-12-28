namespace ProjectFlow.Infrastructure.Models;

public class Invoice
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid CustomerId { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public DateTime InvoiceDate { get; set; }
    public DateTime? DueDate { get; set; }
    public string Currency { get; set; } = "INR";
    public decimal SubTotal { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }
    /// <summary>Unpaid | PartiallyPaid | Paid | Overdue</summary>
    public string PaymentStatus { get; set; } = "Unpaid";
    public string? Notes { get; set; }
    public bool IsDeleted { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class Dispatch
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid CustomerId { get; set; }
    public string DispatchNumber { get; set; } = "";
    public decimal Quantity { get; set; }
    public DateTime DispatchDate { get; set; }
    public string? TransportMode { get; set; }
    public string? VehicleNumber { get; set; }
    public string? TrackingNumber { get; set; }
    public string? DeliveryAddress { get; set; }
    /// <summary>Pending | InTransit | Delivered | Returned</summary>
    public string DeliveryStatus { get; set; } = "Pending";
    public string? Notes { get; set; }
    public bool IsDeleted { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

namespace ProjectFlow.Infrastructure.Models;

public class Material
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Category { get; set; } = "";
    public string Unit { get; set; } = "Nos";
    public decimal AvailableQuantity { get; set; }
    public decimal ReservedQuantity { get; set; }
    public decimal MinimumStock { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? Warehouse { get; set; }
    public string? SupplierName { get; set; }
    public decimal UnitCost { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public class StockMovement
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid MaterialId { get; set; }
    public Guid? ProjectId { get; set; }
    /// <summary>In | Out | Return | Adjustment</summary>
    public string MovementType { get; set; } = "In";
    public decimal Quantity { get; set; }
    public decimal BalanceAfter { get; set; }
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

namespace ProjectFlow.Infrastructure.Models;

/// <summary>A production work order for a project (product, quantity, dates, supervisor).</summary>
public class WorkOrder
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public string Number { get; set; } = "";
    public string Product { get; set; } = "";
    public decimal Quantity { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? SupervisorId { get; set; }
    public DateTime? PlannedStartDate { get; set; }
    public DateTime? PlannedCompletionDate { get; set; }
    public DateTime? ActualStartDate { get; set; }
    public DateTime? ActualCompletionDate { get; set; }
    /// <summary>Draft | InProgress | Paused | Completed | Cancelled</summary>
    public string Status { get; set; } = "Draft";
    public string? Remarks { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>One operation of a work order (cutting, turning, milling …) with its progress.</summary>
public class WorkOrderOperation
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid WorkOrderId { get; set; }
    public int Sequence { get; set; }
    public string Name { get; set; } = "";
    public string? MachineCode { get; set; }
    public Guid? OperatorId { get; set; }
    public decimal PlannedQuantity { get; set; }
    public decimal CompletedQuantity { get; set; }
    public decimal RejectedQuantity { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public int DowntimeMinutes { get; set; }
    /// <summary>Pending | InProgress | Completed</summary>
    public string Status { get; set; } = "Pending";
    public string? Remarks { get; set; }
}

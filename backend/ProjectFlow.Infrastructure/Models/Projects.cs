namespace ProjectFlow.Infrastructure.Models;

public class Project
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid? PurchaseOrderId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public Guid? ManagerId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime ExpectedCompletionDate { get; set; }
    public DateTime? ActualCompletionDate { get; set; }
    public decimal Quantity { get; set; }
    public decimal Value { get; set; }
    /// <summary>Low | Normal | High | Critical</summary>
    public string Priority { get; set; } = "Normal";
    /// <summary>Draft | PendingApproval | Approved | InProgress | OnHold | Delayed | Completed | Cancelled</summary>
    public string Status { get; set; } = "Draft";
    public decimal ProgressPercent { get; set; }
    public string? Remarks { get; set; }
    public bool IsDeleted { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Reusable stage template configured per tenant.</summary>
public class WorkflowStage
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = "";
    public int Sequence { get; set; }
    public Guid? DepartmentId { get; set; }
    public bool RequiresApproval { get; set; }
    public decimal Weight { get; set; } = 1;
    public bool IsActive { get; set; } = true;
}

public class StageDependency
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid StageId { get; set; }
    public Guid DependsOnStageId { get; set; }
}

public class ProjectStage
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid? WorkflowStageId { get; set; }
    public string Name { get; set; } = "";
    public int Sequence { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? AssigneeId { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? TargetDate { get; set; }
    public DateTime? ActualCompletionDate { get; set; }
    /// <summary>NotStarted | InProgress | Completed | Blocked</summary>
    public string Status { get; set; } = "NotStarted";
    public decimal ProgressPercent { get; set; }
    public string? Remarks { get; set; }
    public bool RequiresApproval { get; set; }
    public bool ApprovalGranted { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public class TaskItem
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid? ProjectStageId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public Guid? AssigneeId { get; set; }
    public DateTime? DueDate { get; set; }
    /// <summary>Open | InProgress | Done | Cancelled</summary>
    public string Status { get; set; } = "Open";
    public decimal ProgressPercent { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}

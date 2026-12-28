namespace ProjectFlow.Infrastructure.Models;

/// <summary>
/// The plan of a project: who it is assigned to, the target completion date, the weightage,
/// the time required and the critical percentage. Once confirmed the plan is locked and can
/// only be changed by an authorised user who unlocks it.
/// </summary>
public class ProjectPlan
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }

    /// <summary>Who the plan is assigned to.</summary>
    public Guid? AssignedToUserId { get; set; }

    public DateTime? PlannedStartDate { get; set; }
    public DateTime TargetCompletionDate { get; set; }

    /// <summary>Weightage of this project's plan, 0–100.</summary>
    public decimal WeightagePercent { get; set; }

    /// <summary>Time required to complete, in hours.</summary>
    public decimal EstimatedHours { get; set; }

    /// <summary>Critical percentage, 0–100.</summary>
    public decimal CriticalPercent { get; set; }

    /// <summary>Draft | Locked</summary>
    public string Status { get; set; } = "Draft";

    public string? Notes { get; set; }

    public Guid? LockedByUserId { get; set; }
    public DateTime? LockedAtUtc { get; set; }

    public Guid CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

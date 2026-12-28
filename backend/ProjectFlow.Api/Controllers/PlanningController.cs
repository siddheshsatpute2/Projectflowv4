using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

/// <summary>
/// Project planning: who the plan is assigned to, the target completion date, the weightage,
/// the time required and the critical percentage. Once confirmed the plan is locked.
/// </summary>
[ApiController]
[Route("api/projects/{projectId:guid}/plan")]
public class PlanningController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit) : ControllerBase
{
    public record PlanInput(
        Guid? AssignedToUserId,
        DateTime? PlannedStartDate,
        DateTime TargetCompletionDate,
        decimal WeightagePercent,
        decimal EstimatedHours,
        decimal CriticalPercent,
        string? Notes);

    [HttpGet]
    [HasPermission("Projects.View")]
    public async Task<IActionResult> Get(Guid projectId, CancellationToken ct)
    {
        var plan = await db.ProjectPlans.AsNoTracking().FirstOrDefaultAsync(p => p.ProjectId == projectId, ct);
        if (plan is null) return Ok(new { plan = (object?)null, assignedTo = (object?)null, lockedBy = (object?)null });

        var assignedTo = plan.AssignedToUserId is null ? null :
            await db.Users.AsNoTracking().Where(u => u.Id == plan.AssignedToUserId)
                .Select(u => new { u.Id, u.FullName }).FirstOrDefaultAsync(ct);

        var lockedBy = plan.LockedByUserId is null ? null :
            await db.Users.AsNoTracking().Where(u => u.Id == plan.LockedByUserId)
                .Select(u => new { u.Id, u.FullName }).FirstOrDefaultAsync(ct);

        return Ok(new { plan, assignedTo, lockedBy });
    }

    [HttpPut]
    [HasPermission("Projects.Edit")]
    public async Task<IActionResult> Save(Guid projectId, PlanInput input, CancellationToken ct)
    {
        var project = await db.Projects.FirstOrDefaultAsync(p => p.Id == projectId, ct);
        if (project is null) return NotFound(new { message = "Project not found." });

        if (input.TargetCompletionDate == default) return BadRequest(new { message = "Target completion date is required." });
        if (input.WeightagePercent is < 0 or > 100) return BadRequest(new { message = "Weightage must be between 0 and 100." });
        if (input.CriticalPercent is < 0 or > 100) return BadRequest(new { message = "Critical percentage must be between 0 and 100." });
        if (input.EstimatedHours < 0) return BadRequest(new { message = "Estimated hours cannot be negative." });

        var plan = await db.ProjectPlans.FirstOrDefaultAsync(p => p.ProjectId == projectId, ct);
        if (plan is { Status: "Locked" })
            return Conflict(new { message = "The plan is locked. Unlock it before making changes." });

        var isNew = plan is null;
        if (plan is null)
        {
            plan = new ProjectPlan
            {
                Id = Guid.NewGuid(),
                TenantId = project.TenantId,
                ProjectId = projectId,
                Status = "Draft",
                CreatedBy = tenant.UserId ?? Guid.Empty,
                CreatedAtUtc = DateTime.UtcNow
            };
            db.ProjectPlans.Add(plan);
        }
        else
        {
            plan.UpdatedBy = tenant.UserId;
            plan.UpdatedAtUtc = DateTime.UtcNow;
        }

        plan.AssignedToUserId = input.AssignedToUserId;
        plan.PlannedStartDate = input.PlannedStartDate;
        plan.TargetCompletionDate = input.TargetCompletionDate;
        plan.WeightagePercent = input.WeightagePercent;
        plan.EstimatedHours = input.EstimatedHours;
        plan.CriticalPercent = input.CriticalPercent;
        plan.Notes = input.Notes;

        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(isNew ? "CREATE" : "UPDATE", "ProjectPlan", plan.Id.ToString(), null, new
        {
            plan.AssignedToUserId,
            plan.PlannedStartDate,
            plan.TargetCompletionDate,
            plan.WeightagePercent,
            plan.EstimatedHours,
            plan.CriticalPercent
        }, ct);

        return Ok(plan);
    }

    /// <summary>Confirms the plan: locks it and copies the target date onto the project.</summary>
    [HttpPost("lock")]
    [HasPermission("Projects.Approve")]
    public async Task<IActionResult> Lock(Guid projectId, CancellationToken ct)
    {
        var plan = await db.ProjectPlans.FirstOrDefaultAsync(p => p.ProjectId == projectId, ct);
        if (plan is null) return NotFound(new { message = "Create the plan before locking it." });
        if (plan.Status == "Locked") return Conflict(new { message = "The plan is already locked." });

        plan.Status = "Locked";
        plan.LockedByUserId = tenant.UserId;
        plan.LockedAtUtc = DateTime.UtcNow;

        var project = await db.Projects.FirstOrDefaultAsync(p => p.Id == projectId, ct);
        if (project is not null) project.ExpectedCompletionDate = plan.TargetCompletionDate;

        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("APPROVE", "ProjectPlan", plan.Id.ToString(), null, new { plan.Status, plan.TargetCompletionDate }, ct);

        return Ok(plan);
    }

    [HttpPost("unlock")]
    [HasPermission("Projects.Approve")]
    public async Task<IActionResult> Unlock(Guid projectId, CancellationToken ct)
    {
        var plan = await db.ProjectPlans.FirstOrDefaultAsync(p => p.ProjectId == projectId, ct);
        if (plan is null) return NotFound(new { message = "No plan found." });
        if (plan.Status != "Locked") return Conflict(new { message = "The plan is not locked." });

        plan.Status = "Draft";
        plan.LockedByUserId = null;
        plan.LockedAtUtc = null;
        plan.UpdatedBy = tenant.UserId;
        plan.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("REJECT", "ProjectPlan", plan.Id.ToString(), new { status = "Locked" }, new { plan.Status }, ct);

        return Ok(plan);
    }
}

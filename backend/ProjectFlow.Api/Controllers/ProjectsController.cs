using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/projects")]
public class ProjectsController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit) : ControllerBase
{
    public record ProjectInput(string Name, Guid CustomerId, Guid BranchId, Guid? ManagerId, DateTime StartDate,
        DateTime ExpectedCompletionDate, decimal Quantity, decimal Value, string? Priority, string? Remarks);

    public record StageUpdateInput(string? Status, decimal? ProgressPercent, Guid? AssigneeId, DateTime? StartDate,
        DateTime? TargetDate, string? Remarks, bool OverrideDependencies);

    [HttpGet]
    [HasPermission("Projects.View")]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] Guid? branchId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = db.Projects.AsNoTracking().AsQueryable();

        // Branch Admin sees only their branch.
        if (User.IsInRole("BranchAdmin") && !User.IsInRole("CompanyAdmin") && tenant.BranchId is not null)
            query = query.Where(p => p.BranchId == tenant.BranchId);

        // Department Admin sees only projects that have a stage in their department.
        if (tenant.IsDepartmentScoped && tenant.DepartmentId is not null)
        {
            var departmentId = tenant.DepartmentId.Value;
            query = query.Where(p => db.ProjectStages.Any(s => s.ProjectId == p.Id && s.DepartmentId == departmentId));
        }

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => p.Name.Contains(search) || p.Code.Contains(search));
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(p => p.Status == status);
        if (branchId is not null) query = query.Where(p => p.BranchId == branchId);

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return Ok(new { items, total, page, pageSize });
    }

    [HttpGet("{id:guid}")]
    [HasPermission("Projects.View")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return NotFound();

        if (tenant.IsDepartmentScoped && tenant.DepartmentId is not null)
        {
            var departmentId = tenant.DepartmentId.Value;
            if (!await db.ProjectStages.AnyAsync(s => s.ProjectId == id && s.DepartmentId == departmentId, ct))
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "This project has no stage in your department." });
        }

        var stages = await db.ProjectStages.AsNoTracking().Where(s => s.ProjectId == id).OrderBy(s => s.Sequence).ToListAsync(ct);
        var tasks = await db.Tasks.AsNoTracking().Where(t => t.ProjectId == id).OrderBy(t => t.DueDate).ToListAsync(ct);
        var documents = await db.Documents.AsNoTracking().Where(d => d.ProjectId == id).OrderByDescending(d => d.UploadedAtUtc).ToListAsync(ct);
        var approvals = await db.ApprovalRequests.AsNoTracking().Where(a => a.ProjectId == id).OrderByDescending(a => a.RequestedAtUtc).ToListAsync(ct);
        var activity = await db.AuditLogs.AsNoTracking()
            .Where(a => a.EntityId == id.ToString() || a.EntityName == "Project")
            .OrderByDescending(a => a.TimestampUtc).Take(50).ToListAsync(ct);

        var customer = await db.Customers.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(c => c.Id == project.CustomerId, ct);
        var po = project.PurchaseOrderId is null ? null : await db.PurchaseOrders.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(p => p.Id == project.PurchaseOrderId, ct);

        var stageIds = stages.Select(s => s.WorkflowStageId).Where(x => x != null).Select(x => x!.Value).ToList();
        var dependencies = await db.StageDependencies.AsNoTracking().Where(d => stageIds.Contains(d.StageId)).ToListAsync(ct);

        var assigneeIds = stages.Where(s => s.AssigneeId != null).Select(s => s.AssigneeId!.Value)
            .Concat(tasks.Where(t => t.AssigneeId != null).Select(t => t.AssigneeId!.Value)).Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(u => assigneeIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName }).ToListAsync(ct);

        return Ok(new
        {
            project,
            customer = customer is null ? null : new { customer.Id, customer.Name, customer.Code, customer.Email },
            purchaseOrder = po is null ? null : new { po.Id, po.PoNumber, po.Value, po.DeliveryDate },
            stages = stages.Select(s => new
            {
                s.Id, s.Name, s.Sequence, s.Status, s.ProgressPercent, s.AssigneeId, s.StartDate, s.TargetDate,
                s.ActualCompletionDate, s.Remarks, s.RequiresApproval, s.ApprovalGranted, s.DepartmentId,
                assigneeName = users.FirstOrDefault(u => u.Id == s.AssigneeId)?.FullName,
                dependsOn = dependencies.Where(d => d.StageId == s.WorkflowStageId).Select(d => d.DependsOnStageId).ToList()
            }),
            tasks = tasks.Select(t => new { t.Id, t.Title, t.Status, t.ProgressPercent, t.DueDate, t.AssigneeId, t.ProjectStageId }),
            documents,
            approvals,
            activity
        });
    }

    [HttpPost]
    [HasPermission("Projects.Create")]
    public async Task<IActionResult> Create(ProjectInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(input.Name)) return BadRequest(new { message = "Project name is required." });

        var count = await db.Projects.IgnoreQueryFilters().CountAsync(ct);
        var project = new Project
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, BranchId = input.BranchId,
            CustomerId = input.CustomerId, Code = $"PRJ-{(count + 1):0000}", Name = input.Name.Trim(),
            ManagerId = input.ManagerId, StartDate = input.StartDate, ExpectedCompletionDate = input.ExpectedCompletionDate,
            Quantity = input.Quantity, Value = input.Value,
            Priority = string.IsNullOrWhiteSpace(input.Priority) ? "Normal" : input.Priority!,
            Status = "Draft", ProgressPercent = 0, Remarks = input.Remarks,
            CreatedBy = tenant.UserId.Value, CreatedAtUtc = DateTime.UtcNow
        };

        db.Projects.Add(project);
        await audit.WriteAsync("CREATE", "Project", project.Id.ToString(), null, new { project.Code, project.Name, project.Status }, ct);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetById), new { id = project.Id }, project);
    }

    [HttpPut("{id:guid}")]
    [HasPermission("Projects.Edit")]
    public async Task<IActionResult> Update(Guid id, ProjectInput input, CancellationToken ct)
    {
        if (tenant.UserId is null) return Unauthorized();
        var project = await db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return NotFound();
        if (project.Status is "Completed" or "Cancelled")
            return Conflict(new { message = $"A {project.Status} project cannot be edited." });

        var old = new { project.Name, project.ManagerId, project.ExpectedCompletionDate, project.Priority, project.Value };
        project.Name = input.Name.Trim();
        project.ManagerId = input.ManagerId;
        project.ExpectedCompletionDate = input.ExpectedCompletionDate;
        project.Quantity = input.Quantity;
        project.Value = input.Value;
        project.Priority = string.IsNullOrWhiteSpace(input.Priority) ? project.Priority : input.Priority!;
        project.Remarks = input.Remarks;
        project.UpdatedBy = tenant.UserId;
        project.UpdatedAtUtc = DateTime.UtcNow;

        await audit.WriteAsync("UPDATE", "Project", id.ToString(), old, new { project.Name, project.ManagerId, project.ExpectedCompletionDate, project.Priority, project.Value }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(project);
    }

    [HttpPost("{id:guid}/status")]
    [HasPermission("Projects.Approve")]
    public async Task<IActionResult> ChangeStatus(Guid id, [FromBody] StatusInput input, CancellationToken ct)
    {
        if (tenant.UserId is null) return Unauthorized();
        var project = await db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return NotFound();

        var allowed = new[] { "Draft", "PendingApproval", "Approved", "InProgress", "OnHold", "Delayed", "Completed", "Cancelled" };
        if (!allowed.Contains(input.Status)) return BadRequest(new { message = $"Unknown status '{input.Status}'." });

        var old = project.Status;
        project.Status = input.Status;
        if (input.Status == "Completed") { project.ActualCompletionDate = DateTime.UtcNow; project.ProgressPercent = 100; }
        project.UpdatedBy = tenant.UserId;
        project.UpdatedAtUtc = DateTime.UtcNow;

        await audit.WriteAsync("UPDATE", "Project", id.ToString(), new { Status = old }, new { Status = project.Status }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { project.Id, project.Status });
    }

    [HttpDelete("{id:guid}")]
    [HasPermission("Projects.Delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var project = await db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return NotFound();
        project.IsDeleted = true;
        project.UpdatedAtUtc = DateTime.UtcNow;
        await audit.WriteAsync("DELETE", "Project", id.ToString(), null, new { project.Code, project.Name }, ct);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    public record StatusInput(string Status);

    /// <summary>Updates a stage: progress, status, assignee and dates. Enforces stage dependencies.</summary>
    [HttpPut("{projectId:guid}/stages/{stageId:guid}")]
    [HasPermission("Workflow.Edit")]
    public async Task<IActionResult> UpdateStage(Guid projectId, Guid stageId, StageUpdateInput input, CancellationToken ct)
    {
        if (tenant.UserId is null) return Unauthorized();
        var stage = await db.ProjectStages.FirstOrDefaultAsync(s => s.Id == stageId && s.ProjectId == projectId, ct);
        if (stage is null) return NotFound();
        var project = await db.Projects.FirstOrDefaultAsync(p => p.Id == projectId, ct);
        if (project is null) return NotFound();

        if (tenant.IsDepartmentScoped && tenant.DepartmentId is not null && stage.DepartmentId != tenant.DepartmentId)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "This stage belongs to another department." });

        // Dependency gate: a dependent stage cannot start until its prerequisites are completed.
        if (stage.WorkflowStageId is not null && !string.IsNullOrEmpty(input.Status) && input.Status != "NotStarted")
        {
            var dependencyIds = await db.StageDependencies.Where(d => d.StageId == stage.WorkflowStageId)
                .Select(d => d.DependsOnStageId).ToListAsync(ct);

            if (dependencyIds.Count > 0)
            {
                var prerequisiteStageIds = await db.ProjectStages
                    .Where(s => s.ProjectId == projectId && s.WorkflowStageId != null && dependencyIds.Contains(s.WorkflowStageId!.Value))
                    .Where(s => s.Status != "Completed")
                    .Select(s => s.Name).ToListAsync(ct);

                if (prerequisiteStageIds.Count > 0 && !input.OverrideDependencies)
                {
                    return Conflict(new
                    {
                        message = $"This stage depends on: {string.Join(", ", prerequisiteStageIds)}. Complete them first, or override with the Workflow.Approve permission."
                    });
                }
            }
        }

        var old = new { stage.Status, stage.ProgressPercent, stage.AssigneeId };

        if (!string.IsNullOrWhiteSpace(input.Status)) stage.Status = input.Status!;
        if (input.ProgressPercent is not null) stage.ProgressPercent = Math.Clamp(input.ProgressPercent.Value, 0, 100);
        if (input.AssigneeId is not null) stage.AssigneeId = input.AssigneeId;
        if (input.StartDate is not null) stage.StartDate = input.StartDate;
        if (input.TargetDate is not null) stage.TargetDate = input.TargetDate;
        if (input.Remarks is not null) stage.Remarks = input.Remarks;

        if (stage.Status == "Completed")
        {
            stage.ProgressPercent = 100;
            stage.ActualCompletionDate ??= DateTime.UtcNow;
        }
        else if (stage.ProgressPercent >= 100)
        {
            stage.Status = "Completed";
            stage.ActualCompletionDate ??= DateTime.UtcNow;
        }
        else if (stage.ProgressPercent > 0 && stage.Status == "NotStarted")
        {
            stage.Status = "InProgress";
            stage.StartDate ??= DateTime.UtcNow;
        }

        await audit.WriteAsync("UPDATE", "ProjectStage", stage.Id.ToString(), old,
            new { stage.Status, stage.ProgressPercent, stage.AssigneeId, stage.Remarks }, ct);

        await db.SaveChangesAsync(ct);
        await RecalculateProgressAsync(project, ct);

        return Ok(new { stage.Id, stageStatus = stage.Status, stageProgressPercent = stage.ProgressPercent, projectProgressPercent = project.ProgressPercent, projectStatus = project.Status });
    }

    private async Task RecalculateProgressAsync(Project project, CancellationToken ct)
    {
        var stages = await db.ProjectStages.AsNoTracking().Where(s => s.ProjectId == project.Id).ToListAsync(ct);
        if (stages.Count == 0) return;

        var workflowStageIds = stages.Where(s => s.WorkflowStageId != null).Select(s => s.WorkflowStageId!.Value).ToList();
        var weights = await db.WorkflowStages.IgnoreQueryFilters().AsNoTracking()
            .Where(w => workflowStageIds.Contains(w.Id))
            .ToDictionaryAsync(w => w.Id, w => w.Weight, ct);

        decimal totalWeight = 0, weighted = 0;
        foreach (var stage in stages)
        {
            var weight = stage.WorkflowStageId is not null && weights.TryGetValue(stage.WorkflowStageId.Value, out var w) ? w : 1m;
            if (weight <= 0) weight = 1m;
            totalWeight += weight;
            weighted += weight * stage.ProgressPercent;
        }

        project.ProgressPercent = totalWeight == 0 ? 0 : Math.Round(weighted / totalWeight, 2);
        project.UpdatedAtUtc = DateTime.UtcNow;

        var allCompleted = stages.All(s => s.Status == "Completed");
        if (allCompleted && project.Status is not ("Completed" or "Cancelled"))
        {
            project.Status = "Completed";
            project.ActualCompletionDate ??= DateTime.UtcNow;
        }
        else if (!allCompleted && project.Status == "Approved")
        {
            project.Status = "InProgress";
        }

        await db.SaveChangesAsync(ct);
    }
}

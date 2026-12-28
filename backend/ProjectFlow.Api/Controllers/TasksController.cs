using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/tasks")]
public class TasksController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit) : ControllerBase
{
    public record TaskInput(Guid ProjectId, Guid? ProjectStageId, string Title, string? Description, Guid? AssigneeId, DateTime? DueDate);
    public record TaskUpdateInput(string? Title, string? Description, Guid? AssigneeId, DateTime? DueDate, string? Status, decimal? ProgressPercent);

    [HttpGet]
    [HasPermission("Tasks.View")]
    public async Task<IActionResult> List([FromQuery] Guid? projectId, [FromQuery] bool mine = false,
        [FromQuery] string? status = null, CancellationToken ct = default)
    {
        var query = db.Tasks.AsNoTracking().AsQueryable();
        if (tenant.IsDepartmentScoped && tenant.DepartmentId is not null)
        {
            var departmentId = tenant.DepartmentId.Value;
            var userId = tenant.UserId;
            query = query.Where(t => t.AssigneeId == userId ||
                db.ProjectStages.Any(s => s.Id == t.ProjectStageId && s.DepartmentId == departmentId));
        }
        if (projectId is not null) query = query.Where(t => t.ProjectId == projectId);
        if (mine && tenant.UserId is not null) query = query.Where(t => t.AssigneeId == tenant.UserId);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(t => t.Status == status);

        return Ok(await query.OrderBy(t => t.DueDate).ToListAsync(ct));
    }

    [HttpPost]
    [HasPermission("Tasks.Create")]
    public async Task<IActionResult> Create(TaskInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(input.Title)) return BadRequest(new { message = "Task title is required." });
        if (!await db.Projects.AnyAsync(p => p.Id == input.ProjectId, ct)) return BadRequest(new { message = "Project not found." });

        var task = new TaskItem
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, ProjectId = input.ProjectId,
            ProjectStageId = input.ProjectStageId, Title = input.Title.Trim(), Description = input.Description,
            AssigneeId = input.AssigneeId, DueDate = input.DueDate, Status = "Open", ProgressPercent = 0,
            CreatedBy = tenant.UserId.Value, CreatedAtUtc = DateTime.UtcNow
        };
        db.Tasks.Add(task);
        await audit.WriteAsync("CREATE", "Task", task.Id.ToString(), null, new { task.Title, task.AssigneeId, task.DueDate }, ct);

        if (input.AssigneeId is not null)
        {
            db.Notifications.Add(new Notification
            {
                TenantId = tenant.TenantId.Value, UserId = input.AssigneeId.Value,
                Title = "New task assigned", Message = task.Title, Link = $"/projects/{input.ProjectId}",
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);
        return Ok(task);
    }

    [HttpPut("{id:guid}")]
    [HasPermission("Tasks.Edit")]
    public async Task<IActionResult> Update(Guid id, TaskUpdateInput input, CancellationToken ct)
    {
        var task = await db.Tasks.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (task is null) return NotFound();

        if (tenant.IsDepartmentScoped && tenant.DepartmentId is not null && task.AssigneeId != tenant.UserId)
        {
            var departmentId = tenant.DepartmentId.Value;
            var inDepartment = task.ProjectStageId is not null
                && await db.ProjectStages.AnyAsync(s => s.Id == task.ProjectStageId && s.DepartmentId == departmentId, ct);
            if (!inDepartment)
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "This task belongs to another department." });
        }

        var old = new { task.Title, task.Status, task.ProgressPercent, task.AssigneeId };
        if (!string.IsNullOrWhiteSpace(input.Title)) task.Title = input.Title!.Trim();
        if (input.Description is not null) task.Description = input.Description;
        if (input.AssigneeId is not null) task.AssigneeId = input.AssigneeId;
        if (input.DueDate is not null) task.DueDate = input.DueDate;
        if (!string.IsNullOrWhiteSpace(input.Status)) task.Status = input.Status!;
        if (input.ProgressPercent is not null) task.ProgressPercent = Math.Clamp(input.ProgressPercent.Value, 0, 100);

        if (task.Status == "Done") { task.ProgressPercent = 100; task.CompletedAtUtc ??= DateTime.UtcNow; }
        else if (task.ProgressPercent > 0 && task.Status == "Open") task.Status = "InProgress";

        await audit.WriteAsync("UPDATE", "Task", id.ToString(), old, new { task.Title, task.Status, task.ProgressPercent, task.AssigneeId }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(task);
    }

    [HttpDelete("{id:guid}")]
    [HasPermission("Tasks.Delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var task = await db.Tasks.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (task is null) return NotFound();
        db.Tasks.Remove(task);
        await audit.WriteAsync("DELETE", "Task", id.ToString(), null, new { task.Title }, ct);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}

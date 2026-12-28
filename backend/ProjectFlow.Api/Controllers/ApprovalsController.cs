using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/notifications")]
public class NotificationsController(ProjectFlowDbContext db, ITenantContext tenant) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        if (tenant.UserId is null) return Unauthorized();
        var items = await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == tenant.UserId)
            .OrderByDescending(n => n.CreatedAtUtc).Take(100).ToListAsync(ct);
        return Ok(new { items, unreadCount = items.Count(i => !i.IsRead) });
    }

    [HttpPost("{id:long}/read")]
    public async Task<IActionResult> MarkRead(long id, CancellationToken ct)
    {
        if (tenant.UserId is null) return Unauthorized();
        var notification = await db.Notifications.FirstOrDefaultAsync(n => n.Id == id && n.UserId == tenant.UserId, ct);
        if (notification is null) return NotFound();
        notification.IsRead = true;
        await db.SaveChangesAsync(ct);
        return Ok(new { notification.Id, notification.IsRead });
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        if (tenant.UserId is null) return Unauthorized();
        var items = await db.Notifications.Where(n => n.UserId == tenant.UserId && !n.IsRead).ToListAsync(ct);
        foreach (var item in items) item.IsRead = true;
        await db.SaveChangesAsync(ct);
        return Ok(new { updated = items.Count });
    }
}

[ApiController]
[Route("api/approvals")]
public class ApprovalsController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit) : ControllerBase
{
    public record ApprovalInput(string EntityType, Guid EntityId, Guid? ProjectId, string Title, string? Notes);
    public record DecisionInput(string? Notes);

    [HttpGet]
    [HasPermission("Approvals.View")]
    public async Task<IActionResult> List([FromQuery] string? status, CancellationToken ct)
    {
        var query = db.ApprovalRequests.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(a => a.Status == status);
        return Ok(await query.OrderByDescending(a => a.RequestedAtUtc).Take(200).ToListAsync(ct));
    }

    [HttpPost]
    [HasPermission("Approvals.View")]
    public async Task<IActionResult> Request(ApprovalInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(input.Title)) return BadRequest(new { message = "Title is required." });

        var request = new ApprovalRequest
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, ProjectId = input.ProjectId,
            EntityType = input.EntityType, EntityId = input.EntityId, Title = input.Title.Trim(),
            Notes = input.Notes, Status = "Pending", RequestedBy = tenant.UserId.Value, RequestedAtUtc = DateTime.UtcNow
        };
        db.ApprovalRequests.Add(request);
        await audit.WriteAsync("CREATE", "ApprovalRequest", request.Id.ToString(), null, new { request.Title, request.EntityType }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(request);
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission("Approvals.Approve")]
    public async Task<IActionResult> Approve(Guid id, DecisionInput input, CancellationToken ct)
        => await Decide(id, true, input, ct);

    [HttpPost("{id:guid}/reject")]
    [HasPermission("Approvals.Reject")]
    public async Task<IActionResult> Reject(Guid id, DecisionInput input, CancellationToken ct)
        => await Decide(id, false, input, ct);

    private async Task<IActionResult> Decide(Guid id, bool approved, DecisionInput input, CancellationToken ct)
    {
        if (tenant.UserId is null) return Unauthorized();
        var request = await db.ApprovalRequests.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (request is null) return NotFound();
        if (request.Status != "Pending") return Conflict(new { message = "This request has already been decided." });

        request.Status = approved ? "Approved" : "Rejected";
        request.DecidedBy = tenant.UserId;
        request.DecidedAtUtc = DateTime.UtcNow;
        request.DecisionNotes = input.Notes;

        if (approved && request.EntityType == "ProjectStage")
        {
            var stage = await db.ProjectStages.FirstOrDefaultAsync(s => s.Id == request.EntityId, ct);
            if (stage is not null) stage.ApprovalGranted = true;
        }

        await audit.WriteAsync(approved ? "APPROVE" : "REJECT", "ApprovalRequest", id.ToString(),
            new { Status = "Pending" }, new { request.Status, request.DecisionNotes }, ct);

        if (request.RequestedBy != tenant.UserId)
        {
            db.Notifications.Add(new Notification
            {
                TenantId = request.TenantId, UserId = request.RequestedBy,
                Title = approved ? "Approval granted" : "Approval rejected",
                Message = request.Title, Link = request.ProjectId is null ? null : $"/projects/{request.ProjectId}",
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);
        return Ok(new { request.Id, request.Status });
    }
}

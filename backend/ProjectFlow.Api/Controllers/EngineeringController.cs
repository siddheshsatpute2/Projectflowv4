using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

/// <summary>
/// Engineering &amp; design: drawings of a project with revision control and the approval workflow
/// Draft → Submitted → UnderReview → Approved / Rejected (or a new revision).
/// </summary>
[ApiController]
[Route("api/projects/{projectId:guid}/drawings")]
public class EngineeringController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit) : ControllerBase
{
    public record DrawingInput(
        string? DesignNumber, string? DrawingNumber, string? Title, Guid? AssignedEngineerId,
        DateTime? DesignStartDate, string? Remarks);

    public record DecisionInput(string? Comments);

    [HttpGet]
    [HasPermission("Engineering.View")]
    public async Task<IActionResult> List(Guid projectId, CancellationToken ct)
    {
        var drawings = await db.DesignDrawings.AsNoTracking()
            .Where(d => d.ProjectId == projectId)
            .OrderBy(d => d.DrawingNumber).ThenByDescending(d => d.Revision)
            .ToListAsync(ct);

        var engineerIds = drawings.Where(d => d.AssignedEngineerId != null).Select(d => d.AssignedEngineerId!.Value).Distinct().ToList();
        var engineers = await db.Users.AsNoTracking().Where(u => engineerIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName }).ToListAsync(ct);

        return Ok(drawings.Select(d => new
        {
            d.Id, d.ProjectId, d.DesignNumber, d.DrawingNumber, d.Title, d.Revision,
            d.AssignedEngineerId,
            engineerName = engineers.FirstOrDefault(e => e.Id == d.AssignedEngineerId)?.FullName,
            d.DesignStartDate, d.SubmissionDate, d.ReleaseDate, d.Status, d.Remarks,
            d.SubmittedAtUtc, d.ReviewedAtUtc, d.ApprovedAtUtc, d.RejectionReason, d.ApprovalComments
        }));
    }

    [HttpPost]
    [HasPermission("Engineering.Create")]
    public async Task<IActionResult> Create(Guid projectId, DrawingInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct)) return NotFound(new { message = "Project not found." });
        if (string.IsNullOrWhiteSpace(input.DrawingNumber) || string.IsNullOrWhiteSpace(input.Title))
            return BadRequest(new { message = "Drawing number and title are required." });

        var drawingNumber = input.DrawingNumber.Trim().ToUpperInvariant();
        var lastRevision = await db.DesignDrawings
            .Where(d => d.ProjectId == projectId && d.DrawingNumber == drawingNumber)
            .MaxAsync(d => (int?)d.Revision, ct) ?? 0;

        var drawing = new DesignDrawing
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.TenantId.Value,
            ProjectId = projectId,
            DesignNumber = input.DesignNumber?.Trim() ?? "",
            DrawingNumber = drawingNumber,
            Title = input.Title.Trim(),
            Revision = lastRevision + 1,
            AssignedEngineerId = input.AssignedEngineerId,
            DesignStartDate = input.DesignStartDate,
            Remarks = input.Remarks,
            Status = "Draft",
            CreatedBy = tenant.UserId.Value,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.DesignDrawings.Add(drawing);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("CREATE", "DesignDrawing", drawing.Id.ToString(), null,
            new { drawing.DrawingNumber, drawing.Title, drawing.Revision }, ct);

        return Ok(drawing);
    }

    [HttpPut("{id:guid}")]
    [HasPermission("Engineering.Edit")]
    public async Task<IActionResult> Update(Guid projectId, Guid id, DrawingInput input, CancellationToken ct)
    {
        var drawing = await db.DesignDrawings.FirstOrDefaultAsync(d => d.Id == id && d.ProjectId == projectId, ct);
        if (drawing is null) return NotFound();
        if (drawing.Status is "Approved" or "Submitted" or "UnderReview")
            return Conflict(new { message = $"The drawing is {drawing.Status} — create a new revision to change it." });

        drawing.DesignNumber = input.DesignNumber?.Trim() ?? drawing.DesignNumber;
        drawing.Title = input.Title?.Trim() ?? drawing.Title;
        drawing.AssignedEngineerId = input.AssignedEngineerId;
        drawing.DesignStartDate = input.DesignStartDate;
        drawing.Remarks = input.Remarks;
        drawing.UpdatedBy = tenant.UserId;
        drawing.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("UPDATE", "DesignDrawing", drawing.Id.ToString(), null,
            new { drawing.Title, drawing.AssignedEngineerId, drawing.Revision }, ct);

        return Ok(drawing);
    }

    [HttpPost("{id:guid}/submit")]
    [HasPermission("Engineering.Edit")]
    public async Task<IActionResult> Submit(Guid projectId, Guid id, CancellationToken ct)
    {
        var drawing = await db.DesignDrawings.FirstOrDefaultAsync(d => d.Id == id && d.ProjectId == projectId, ct);
        if (drawing is null) return NotFound();
        if (drawing.Status is not ("Draft" or "RevisionRequired"))
            return Conflict(new { message = $"A drawing in status {drawing.Status} cannot be submitted." });

        drawing.Status = "Submitted";
        drawing.SubmittedBy = tenant.UserId;
        drawing.SubmittedAtUtc = DateTime.UtcNow;
        drawing.SubmissionDate = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("UPDATE", "DesignDrawing", drawing.Id.ToString(), new { status = "Draft" }, new { drawing.Status }, ct);
        return Ok(new { drawing.Id, drawing.Status });
    }

    [HttpPost("{id:guid}/review")]
    [HasPermission("Engineering.Approve")]
    public async Task<IActionResult> StartReview(Guid projectId, Guid id, CancellationToken ct)
    {
        var drawing = await db.DesignDrawings.FirstOrDefaultAsync(d => d.Id == id && d.ProjectId == projectId, ct);
        if (drawing is null) return NotFound();
        if (drawing.Status != "Submitted") return Conflict(new { message = "Only a submitted drawing can go under review." });

        drawing.Status = "UnderReview";
        drawing.ReviewedBy = tenant.UserId;
        drawing.ReviewedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("UPDATE", "DesignDrawing", drawing.Id.ToString(), null, new { drawing.Status }, ct);
        return Ok(new { drawing.Id, drawing.Status });
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission("Engineering.Approve")]
    public async Task<IActionResult> Approve(Guid projectId, Guid id, [FromBody] DecisionInput? input, CancellationToken ct)
    {
        var drawing = await db.DesignDrawings.FirstOrDefaultAsync(d => d.Id == id && d.ProjectId == projectId, ct);
        if (drawing is null) return NotFound();
        if (drawing.Status is not ("Submitted" or "UnderReview"))
            return Conflict(new { message = "Only a submitted or in-review drawing can be approved." });

        drawing.Status = "Approved";
        drawing.ApprovedBy = tenant.UserId;
        drawing.ApprovedAtUtc = DateTime.UtcNow;
        drawing.ReleaseDate = DateTime.UtcNow;
        drawing.ApprovalComments = input?.Comments;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("APPROVE", "DesignDrawing", drawing.Id.ToString(), null, new { drawing.Status, drawing.Revision }, ct);
        return Ok(new { drawing.Id, drawing.Status });
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission("Engineering.Reject")]
    public async Task<IActionResult> Reject(Guid projectId, Guid id, [FromBody] DecisionInput? input, CancellationToken ct)
    {
        var drawing = await db.DesignDrawings.FirstOrDefaultAsync(d => d.Id == id && d.ProjectId == projectId, ct);
        if (drawing is null) return NotFound();
        if (drawing.Status is not ("Submitted" or "UnderReview"))
            return Conflict(new { message = "Only a submitted or in-review drawing can be rejected." });

        drawing.Status = "Rejected";
        drawing.RejectionReason = string.IsNullOrWhiteSpace(input?.Comments) ? "Rejected" : input!.Comments;
        drawing.ReviewedBy = tenant.UserId;
        drawing.ReviewedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("REJECT", "DesignDrawing", drawing.Id.ToString(), null, new { drawing.Status, drawing.RejectionReason }, ct);
        return Ok(new { drawing.Id, drawing.Status });
    }

    /// <summary>Creates the next revision of the drawing (copy, Revision + 1, back to Draft).</summary>
    [HttpPost("{id:guid}/revise")]
    [HasPermission("Engineering.Create")]
    public async Task<IActionResult> Revise(Guid projectId, Guid id, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        var drawing = await db.DesignDrawings.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id && d.ProjectId == projectId, ct);
        if (drawing is null) return NotFound();

        var latest = await db.DesignDrawings
            .Where(d => d.ProjectId == projectId && d.DrawingNumber == drawing.DrawingNumber)
            .MaxAsync(d => (int?)d.Revision, ct) ?? drawing.Revision;

        var next = new DesignDrawing
        {
            Id = Guid.NewGuid(),
            TenantId = drawing.TenantId,
            ProjectId = drawing.ProjectId,
            DesignNumber = drawing.DesignNumber,
            DrawingNumber = drawing.DrawingNumber,
            Title = drawing.Title,
            Revision = latest + 1,
            AssignedEngineerId = drawing.AssignedEngineerId,
            DesignStartDate = drawing.DesignStartDate,
            Remarks = drawing.Remarks,
            Status = "Draft",
            CreatedBy = tenant.UserId.Value,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.DesignDrawings.Add(next);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("CREATE", "DesignDrawing", next.Id.ToString(), null,
            new { next.DrawingNumber, next.Revision, next.Status }, ct);

        return Ok(next);
    }
}

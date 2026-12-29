using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

/// <summary>Quality management: inspection records (incoming / in-process / final) and NCRs with corrective actions.</summary>
[ApiController]
[Route("api/quality")]
public class QualityController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit, SettingsService settings) : ControllerBase
{
    public record InspectionInput(
        Guid ProjectId, Guid? ProjectStageId, Guid? WorkOrderId, string? InspectionStage, DateTime? InspectionDate,
        string? Parameters, string? RequiredSpec, string? ActualMeasurement, string? Result, string? Remarks, Guid? InspectorId);

    public record NcrInput(Guid ProjectId, Guid? InspectionId, string Description, string? Severity, Guid? AssignedToUserId,
        string? CorrectiveAction, string? PreventiveAction, string? Status);

    [HttpGet("inspections")]
    [HasPermission("Quality.View")]
    public async Task<IActionResult> Inspections([FromQuery] Guid? projectId, [FromQuery] string? result, CancellationToken ct = default)
    {
        var query = db.QualityInspections.AsNoTracking().AsQueryable();
        if (projectId is not null) query = query.Where(i => i.ProjectId == projectId);
        if (!string.IsNullOrWhiteSpace(result)) query = query.Where(i => i.Result == result);

        var items = await query.OrderByDescending(i => i.InspectionDate).Take(300).ToListAsync(ct);
        var projectIds = items.Select(i => i.ProjectId).Distinct().ToList();
        var projects = await db.Projects.AsNoTracking().Where(p => projectIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Code, p.Name }).ToListAsync(ct);

        return Ok(items.Select(i => new
        {
            i.Id, i.ProjectId, i.ProjectStageId, i.WorkOrderId, i.InspectionNumber, i.InspectionDate, i.InspectionStage,
            i.Parameters, i.RequiredSpec, i.ActualMeasurement, i.Result, i.Remarks, i.InspectorId,
            projectName = projects.FirstOrDefault(p => p.Id == i.ProjectId)?.Name,
            projectCode = projects.FirstOrDefault(p => p.Id == i.ProjectId)?.Code
        }));
    }

    [HttpPost("inspections")]
    [HasPermission("Quality.Create")]
    public async Task<IActionResult> CreateInspection(InspectionInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (!await db.Projects.AnyAsync(p => p.Id == input.ProjectId, ct)) return BadRequest(new { message = "Project not found." });

        var number = await NextNumberAsync("QI", ct);
        var inspection = new QualityInspection
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.TenantId.Value,
            ProjectId = input.ProjectId,
            ProjectStageId = input.ProjectStageId,
            WorkOrderId = input.WorkOrderId,
            InspectionNumber = number,
            InspectionDate = input.InspectionDate ?? DateTime.UtcNow,
            InspectionStage = string.IsNullOrWhiteSpace(input.InspectionStage) ? "InProcess" : input.InspectionStage!,
            Parameters = input.Parameters,
            RequiredSpec = input.RequiredSpec,
            ActualMeasurement = input.ActualMeasurement,
            Result = string.IsNullOrWhiteSpace(input.Result) ? "Pending" : input.Result!,
            Remarks = input.Remarks,
            InspectorId = input.InspectorId,
            InspectedBy = input.InspectorId ?? tenant.UserId.Value,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.QualityInspections.Add(inspection);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("CREATE", "QualityInspection", inspection.Id.ToString(), null,
            new { inspection.InspectionNumber, inspection.Result, inspection.InspectionStage }, ct);

        return Ok(inspection);
    }

    [HttpPut("inspections/{id:guid}")]
    [HasPermission("Quality.Edit")]
    public async Task<IActionResult> UpdateInspection(Guid id, InspectionInput input, CancellationToken ct)
    {
        var inspection = await db.QualityInspections.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (inspection is null) return NotFound();

        var old = new { inspection.Result, inspection.InspectionStage, inspection.ActualMeasurement };
        inspection.InspectionStage = string.IsNullOrWhiteSpace(input.InspectionStage) ? inspection.InspectionStage : input.InspectionStage!;
        inspection.Parameters = input.Parameters ?? inspection.Parameters;
        inspection.RequiredSpec = input.RequiredSpec ?? inspection.RequiredSpec;
        inspection.ActualMeasurement = input.ActualMeasurement ?? inspection.ActualMeasurement;
        inspection.Result = string.IsNullOrWhiteSpace(input.Result) ? inspection.Result : input.Result!;
        inspection.Remarks = input.Remarks ?? inspection.Remarks;
        if (input.InspectorId is not null) inspection.InspectorId = input.InspectorId;

        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("UPDATE", "QualityInspection", inspection.Id.ToString(), old,
            new { inspection.Result, inspection.InspectionStage, inspection.ActualMeasurement }, ct);

        return Ok(inspection);
    }

    [HttpGet("ncrs")]
    [HasPermission("Quality.View")]
    public async Task<IActionResult> Ncrs([FromQuery] Guid? projectId, [FromQuery] string? status, CancellationToken ct = default)
    {
        var query = db.NonConformances.AsNoTracking().AsQueryable();
        if (projectId is not null) query = query.Where(n => n.ProjectId == projectId);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(n => n.Status == status);

        var items = await query.OrderByDescending(n => n.RaisedAtUtc).Take(300).ToListAsync(ct);
        var projectIds = items.Select(n => n.ProjectId).Distinct().ToList();
        var projects = await db.Projects.AsNoTracking().Where(p => projectIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Code, p.Name }).ToListAsync(ct);

        return Ok(items.Select(n => new
        {
            n.Id, n.ProjectId, n.InspectionId, n.NcrNumber, n.Description, n.Severity, n.Status,
            n.CorrectiveAction, n.PreventiveAction, n.AssignedToUserId, n.RaisedAtUtc, n.ClosedAtUtc,
            projectName = projects.FirstOrDefault(p => p.Id == n.ProjectId)?.Name,
            projectCode = projects.FirstOrDefault(p => p.Id == n.ProjectId)?.Code
        }));
    }

    [HttpPost("ncrs")]
    [HasPermission("Quality.Create")]
    public async Task<IActionResult> CreateNcr(NcrInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (!await db.Projects.AnyAsync(p => p.Id == input.ProjectId, ct)) return BadRequest(new { message = "Project not found." });
        if (string.IsNullOrWhiteSpace(input.Description)) return BadRequest(new { message = "Description is required." });

        var ncr = new NonConformance
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.TenantId.Value,
            ProjectId = input.ProjectId,
            InspectionId = input.InspectionId,
            NcrNumber = await NextNumberAsync("NCR", ct),
            Description = input.Description.Trim(),
            Severity = string.IsNullOrWhiteSpace(input.Severity) ? "Major" : input.Severity!,
            Status = "Open",
            AssignedToUserId = input.AssignedToUserId,
            RaisedBy = tenant.UserId.Value,
            RaisedAtUtc = DateTime.UtcNow
        };

        db.NonConformances.Add(ncr);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("CREATE", "NonConformance", ncr.Id.ToString(), null,
            new { ncr.NcrNumber, ncr.Severity, ncr.Status }, ct);

        return Ok(ncr);
    }

    [HttpPut("ncrs/{id:guid}")]
    [HasPermission("Quality.Edit")]
    public async Task<IActionResult> UpdateNcr(Guid id, NcrInput input, CancellationToken ct)
    {
        var ncr = await db.NonConformances.FirstOrDefaultAsync(n => n.Id == id, ct);
        if (ncr is null) return NotFound();

        var old = new { ncr.Status, ncr.Severity, ncr.CorrectiveAction };
        if (!string.IsNullOrWhiteSpace(input.Description)) ncr.Description = input.Description.Trim();
        if (!string.IsNullOrWhiteSpace(input.Severity)) ncr.Severity = input.Severity!;
        if (!string.IsNullOrWhiteSpace(input.Status)) ncr.Status = input.Status!;
        if (input.CorrectiveAction is not null) ncr.CorrectiveAction = input.CorrectiveAction;
        if (input.PreventiveAction is not null) ncr.PreventiveAction = input.PreventiveAction;
        if (input.AssignedToUserId is not null) ncr.AssignedToUserId = input.AssignedToUserId;

        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("UPDATE", "NonConformance", ncr.Id.ToString(), old,
            new { ncr.Status, ncr.Severity, ncr.CorrectiveAction }, ct);

        return Ok(ncr);
    }

    [HttpPost("ncrs/{id:guid}/close")]
    [HasPermission("Quality.Approve")]
    public async Task<IActionResult> CloseNcr(Guid id, CancellationToken ct)
    {
        var ncr = await db.NonConformances.FirstOrDefaultAsync(n => n.Id == id, ct);
        if (ncr is null) return NotFound();
        if (ncr.Status == "Closed") return Conflict(new { message = "This NCR is already closed." });
        if (string.IsNullOrWhiteSpace(ncr.CorrectiveAction))
            return Conflict(new { message = "Record the corrective action before closing the NCR." });

        ncr.Status = "Closed";
        ncr.ClosedBy = tenant.UserId;
        ncr.ClosedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("APPROVE", "NonConformance", ncr.Id.ToString(), new { status = "Open" }, new { ncr.Status }, ct);
        return Ok(new { ncr.Id, ncr.Status });
    }

    private async Task<string> NextNumberAsync(string kind, CancellationToken ct)
    {
        if (kind == "QI")
        {
            var prefix = await settings.GetAsync(tenant.TenantId, "Numbering.Inspection", "QI", ct);
            var count = await db.QualityInspections.IgnoreQueryFilters().CountAsync(i => i.TenantId == tenant.TenantId, ct);
            return $"{prefix}-{count + 1:0000}";
        }
        var ncrPrefix = await settings.GetAsync(tenant.TenantId, "Numbering.Ncr", "NCR", ct);
        var ncrCount = await db.NonConformances.IgnoreQueryFilters().CountAsync(n => n.TenantId == tenant.TenantId, ct);
        return $"{ncrPrefix}-{ncrCount + 1:0000}";
    }
}

using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/purchase-orders")]
public class PurchaseOrdersController(
    ProjectFlowDbContext db,
    ITenantContext tenant,
    IAuditWriter audit) : ControllerBase
{
    public record PurchaseOrderInput(
        Guid CustomerId, string PoNumber, string ProjectName, string? BuyerName, string? CustomerRepresentative,
        string? Currency, decimal Quantity, DateTime PoDate, DateTime? DeliveryDate, decimal Value,
        string? Terms, string? Remarks, string? ConfirmationStatus, Guid? BranchId);

    public record RevisionInput(string? ChangeSummary, string? AttachmentFileName, string? AttachmentPath);

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    private static object Snapshot(PurchaseOrder po) => new
    {
        po.PoNumber, po.ProjectName, po.BuyerName, po.CustomerRepresentative, po.Currency,
        po.Quantity, po.PoDate, po.DeliveryDate, po.Value, po.Terms, po.Remarks, po.ConfirmationStatus
    };

    [HttpGet]
    [HasPermission("PurchaseOrders.View")]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] Guid? customerId,
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = db.PurchaseOrders.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => p.PoNumber.Contains(search) || p.ProjectName.Contains(search));
        if (customerId is not null) query = query.Where(p => p.CustomerId == customerId);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(p => p.ApprovalStatus == status);

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.PoDate).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var customerIds = items.Select(i => i.CustomerId).Distinct().ToList();
        var customers = await db.Customers.IgnoreQueryFilters().AsNoTracking()
            .Where(c => customerIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Name })
            .ToListAsync(ct);

        return Ok(new
        {
            items = items.Select(p => new
            {
                p.Id, p.PoNumber, p.ProjectName, p.CustomerId, p.Currency, p.Quantity, p.PoDate, p.DeliveryDate,
                p.Value, p.ApprovalStatus, p.ConfirmationStatus, p.CurrentRevision,
                customerName = customers.FirstOrDefault(c => c.Id == p.CustomerId)?.Name
            }),
            total, page, pageSize
        });
    }

    [HttpGet("{id:guid}")]
    [HasPermission("PurchaseOrders.View")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var po = await db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        if (po is null) return NotFound();
        var revisions = await db.PurchaseOrderRevisions.AsNoTracking()
            .Where(r => r.PurchaseOrderId == id).OrderByDescending(r => r.RevisionNumber).ToListAsync(ct);
        var customer = await db.Customers.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(c => c.Id == po.CustomerId, ct);
        var project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.PurchaseOrderId == id, ct);
        var lines = await db.PurchaseOrderLines.AsNoTracking()
            .Where(l => l.PurchaseOrderId == id).OrderBy(l => l.LineNumber).ToListAsync(ct);
        return Ok(new { po, revisions, customer, projectId = project?.Id, lines });
    }

    [HttpPost]
    [HasPermission("PurchaseOrders.Create")]
    public async Task<IActionResult> Create(PurchaseOrderInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(input.PoNumber)) return BadRequest(new { message = "PO number is required." });
        if (!await db.Customers.AnyAsync(c => c.Id == input.CustomerId, ct)) return BadRequest(new { message = "Customer not found." });

        var poNumber = input.PoNumber.Trim().ToUpperInvariant();
        if (await db.PurchaseOrders.AnyAsync(p => p.PoNumber == poNumber, ct))
            return Conflict(new { message = "A purchase order with this number already exists." });

        var po = new PurchaseOrder
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, BranchId = input.BranchId ?? tenant.BranchId,
            CustomerId = input.CustomerId, PoNumber = poNumber, ProjectName = input.ProjectName?.Trim() ?? string.Empty,
            BuyerName = input.BuyerName, CustomerRepresentative = input.CustomerRepresentative,
            Currency = string.IsNullOrWhiteSpace(input.Currency) ? "INR" : input.Currency!,
            Quantity = input.Quantity, PoDate = input.PoDate, DeliveryDate = input.DeliveryDate, Value = input.Value,
            Terms = input.Terms, Remarks = input.Remarks,
            ConfirmationStatus = string.IsNullOrWhiteSpace(input.ConfirmationStatus) ? "Pending" : input.ConfirmationStatus!,
            CurrentRevision = 1, ApprovalStatus = "Draft",
            CreatedBy = tenant.UserId.Value, CreatedAtUtc = DateTime.UtcNow
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.PurchaseOrders.Add(po);
        db.PurchaseOrderRevisions.Add(new PurchaseOrderRevision
        {
            Id = Guid.NewGuid(), TenantId = po.TenantId, PurchaseOrderId = po.Id, RevisionNumber = 1,
            SnapshotJson = JsonSerializer.Serialize(Snapshot(po), JsonOptions),
            ChangeSummary = "Initial revision", CreatedBy = tenant.UserId.Value, CreatedAtUtc = DateTime.UtcNow
        });
        await audit.WriteAsync("CREATE", "PurchaseOrder", po.Id.ToString(), null, Snapshot(po), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = po.Id }, po);
    }

    [HttpPut("{id:guid}")]
    [HasPermission("PurchaseOrders.Edit")]
    public async Task<IActionResult> Update(Guid id, PurchaseOrderInput input, CancellationToken ct)
    {
        if (tenant.UserId is null) return Unauthorized();
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (po is null) return NotFound();

        if (po.ApprovalStatus == "Approved")
            return Conflict(new { message = "This purchase order is approved and locked. Create a new revision to change it." });

        var old = Snapshot(po);
        po.ProjectName = input.ProjectName?.Trim() ?? po.ProjectName;
        po.BuyerName = input.BuyerName;
        po.CustomerRepresentative = input.CustomerRepresentative;
        po.Currency = string.IsNullOrWhiteSpace(input.Currency) ? po.Currency : input.Currency!;
        po.Quantity = input.Quantity;
        po.PoDate = input.PoDate;
        po.DeliveryDate = input.DeliveryDate;
        po.Value = input.Value;
        po.Terms = input.Terms;
        po.Remarks = input.Remarks;
        if (!string.IsNullOrWhiteSpace(input.ConfirmationStatus)) po.ConfirmationStatus = input.ConfirmationStatus!;
        po.UpdatedBy = tenant.UserId;
        po.UpdatedAtUtc = DateTime.UtcNow;

        await audit.WriteAsync("UPDATE", "PurchaseOrder", id.ToString(), old, Snapshot(po), ct);
        await db.SaveChangesAsync(ct);
        return Ok(po);
    }

    [HttpPost("{id:guid}/revisions")]
    [HasPermission("PurchaseOrders.Edit")]
    public async Task<IActionResult> CreateRevision(Guid id, RevisionInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (po is null) return NotFound();

        var last = await db.PurchaseOrderRevisions.Where(r => r.PurchaseOrderId == id)
            .OrderByDescending(r => r.RevisionNumber).FirstOrDefaultAsync(ct);

        po.CurrentRevision += 1;
        po.ApprovalStatus = "PendingApproval";
        po.UpdatedBy = tenant.UserId;
        po.UpdatedAtUtc = DateTime.UtcNow;

        var revision = new PurchaseOrderRevision
        {
            Id = Guid.NewGuid(), TenantId = po.TenantId, PurchaseOrderId = po.Id, RevisionNumber = po.CurrentRevision,
            SnapshotJson = JsonSerializer.Serialize(Snapshot(po), JsonOptions),
            ChangeSummary = input.ChangeSummary, AttachmentFileName = input.AttachmentFileName, AttachmentPath = input.AttachmentPath,
            CreatedBy = tenant.UserId.Value, CreatedAtUtc = DateTime.UtcNow
        };
        db.PurchaseOrderRevisions.Add(revision);

        await audit.WriteAsync("UPDATE", "PurchaseOrder", id.ToString(), last?.SnapshotJson, revision.SnapshotJson, ct);
        await db.SaveChangesAsync(ct);
        return Ok(revision);
    }

    public record LineInput(string? ItemCode, string? Description, decimal Quantity, string? Unit, decimal UnitPrice, DateTime? DeliveryDate, string? Revision);

    [HttpPost("{id:guid}/lines")]
    [HasPermission("PurchaseOrders.Edit")]
    public async Task<IActionResult> AddLine(Guid id, LineInput input, CancellationToken ct)
    {
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (po is null) return NotFound();
        if (po.ApprovalStatus == "Approved")
            return Conflict(new { message = "This purchase order is approved and locked. Create a new revision to change it." });
        if (input.Quantity <= 0) return BadRequest(new { message = "Quantity must be greater than zero." });
        if (input.UnitPrice < 0) return BadRequest(new { message = "Unit price cannot be negative." });

        var nextNumber = (await db.PurchaseOrderLines.Where(l => l.PurchaseOrderId == id).MaxAsync(l => (int?)l.LineNumber, ct) ?? 0) + 1;
        var line = new PurchaseOrderLine
        {
            Id = Guid.NewGuid(),
            TenantId = po.TenantId,
            PurchaseOrderId = id,
            LineNumber = nextNumber,
            ItemCode = input.ItemCode?.Trim() ?? "",
            Description = input.Description?.Trim() ?? "",
            Quantity = input.Quantity,
            Unit = string.IsNullOrWhiteSpace(input.Unit) ? "Nos" : input.Unit!.Trim(),
            UnitPrice = input.UnitPrice,
            Total = Math.Round(input.Quantity * input.UnitPrice, 2),
            DeliveryDate = input.DeliveryDate,
            Revision = input.Revision,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.PurchaseOrderLines.Add(line);
        await db.SaveChangesAsync(ct);
        await RecalculateFromLinesAsync(po, ct);
        await audit.WriteAsync("CREATE", "PurchaseOrderLine", line.Id.ToString(), null,
            new { line.ItemCode, line.Quantity, line.UnitPrice, line.Total }, ct);

        return Ok(line);
    }

    [HttpPut("{id:guid}/lines/{lineId:guid}")]
    [HasPermission("PurchaseOrders.Edit")]
    public async Task<IActionResult> UpdateLine(Guid id, Guid lineId, LineInput input, CancellationToken ct)
    {
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (po is null) return NotFound();
        if (po.ApprovalStatus == "Approved")
            return Conflict(new { message = "This purchase order is approved and locked. Create a new revision to change it." });

        var line = await db.PurchaseOrderLines.FirstOrDefaultAsync(l => l.Id == lineId && l.PurchaseOrderId == id, ct);
        if (line is null) return NotFound();
        if (input.Quantity <= 0) return BadRequest(new { message = "Quantity must be greater than zero." });
        if (input.UnitPrice < 0) return BadRequest(new { message = "Unit price cannot be negative." });

        var old = new { line.ItemCode, line.Description, line.Quantity, line.UnitPrice, line.Total };
        line.ItemCode = input.ItemCode?.Trim() ?? "";
        line.Description = input.Description?.Trim() ?? "";
        line.Quantity = input.Quantity;
        line.Unit = string.IsNullOrWhiteSpace(input.Unit) ? "Nos" : input.Unit!.Trim();
        line.UnitPrice = input.UnitPrice;
        line.Total = Math.Round(input.Quantity * input.UnitPrice, 2);
        line.DeliveryDate = input.DeliveryDate;
        line.Revision = input.Revision;

        await db.SaveChangesAsync(ct);
        await RecalculateFromLinesAsync(po, ct);
        await audit.WriteAsync("UPDATE", "PurchaseOrderLine", line.Id.ToString(), old,
            new { line.ItemCode, line.Description, line.Quantity, line.UnitPrice, line.Total }, ct);

        return Ok(line);
    }

    [HttpDelete("{id:guid}/lines/{lineId:guid}")]
    [HasPermission("PurchaseOrders.Edit")]
    public async Task<IActionResult> DeleteLine(Guid id, Guid lineId, CancellationToken ct)
    {
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (po is null) return NotFound();
        if (po.ApprovalStatus == "Approved")
            return Conflict(new { message = "This purchase order is approved and locked. Create a new revision to change it." });

        var line = await db.PurchaseOrderLines.FirstOrDefaultAsync(l => l.Id == lineId && l.PurchaseOrderId == id, ct);
        if (line is null) return NotFound();

        db.PurchaseOrderLines.Remove(line);
        await db.SaveChangesAsync(ct);
        await RecalculateFromLinesAsync(po, ct);
        await audit.WriteAsync("DELETE", "PurchaseOrderLine", line.Id.ToString(),
            new { line.ItemCode, line.Quantity, line.UnitPrice, line.Total }, null, ct);

        return NoContent();
    }

    /// <summary>When a PO has line items, its quantity and value are the sum of the lines.</summary>
    private async Task RecalculateFromLinesAsync(PurchaseOrder po, CancellationToken ct)
    {
        var totals = await db.PurchaseOrderLines.Where(l => l.PurchaseOrderId == po.Id)
            .GroupBy(_ => 1)
            .Select(g => new { Quantity = g.Sum(l => l.Quantity), Value = g.Sum(l => l.Total) })
            .FirstOrDefaultAsync(ct);

        if (totals is null) return;
        po.Quantity = totals.Quantity;
        po.Value = totals.Value;
        po.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    [HttpPost("{id:guid}/submit")]
    [HasPermission("PurchaseOrders.Edit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken ct)
    {
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (po is null) return NotFound();
        if (po.ApprovalStatus is not ("Draft" or "Rejected"))
            return Conflict(new { message = $"Cannot submit a purchase order in status {po.ApprovalStatus}." });

        po.ApprovalStatus = "PendingApproval";
        po.UpdatedAtUtc = DateTime.UtcNow;
        await audit.WriteAsync("UPDATE", "PurchaseOrder", id.ToString(), null, new { po.ApprovalStatus }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { po.Id, po.ApprovalStatus });
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission("PurchaseOrders.Approve")]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct)
    {
        if (tenant.UserId is null) return Unauthorized();
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (po is null) return NotFound();
        if (po.ApprovalStatus != "PendingApproval")
            return Conflict(new { message = "Only a purchase order pending approval can be approved." });

        po.ApprovalStatus = "Approved";
        po.ConfirmationStatus = "Confirmed";
        po.UpdatedBy = tenant.UserId;
        po.UpdatedAtUtc = DateTime.UtcNow;
        await audit.WriteAsync("APPROVE", "PurchaseOrder", id.ToString(), new { ApprovalStatus = "PendingApproval" }, new { po.ApprovalStatus }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { po.Id, po.ApprovalStatus });
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission("PurchaseOrders.Reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] RejectInput? input, CancellationToken ct)
    {
        if (tenant.UserId is null) return Unauthorized();
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (po is null) return NotFound();
        if (po.ApprovalStatus != "PendingApproval")
            return Conflict(new { message = "Only a purchase order pending approval can be rejected." });

        po.ApprovalStatus = "Rejected";
        po.Remarks = string.IsNullOrWhiteSpace(input?.Reason) ? po.Remarks : $"{po.Remarks} | Rejected: {input!.Reason}";
        po.UpdatedBy = tenant.UserId;
        po.UpdatedAtUtc = DateTime.UtcNow;
        await audit.WriteAsync("REJECT", "PurchaseOrder", id.ToString(), new { ApprovalStatus = "PendingApproval" }, new { po.ApprovalStatus, input?.Reason }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { po.Id, po.ApprovalStatus });
    }

    public record RejectInput(string? Reason);

    /// <summary>Generates a project (with its stage plan) from an approved purchase order.</summary>
    [HttpPost("{id:guid}/generate-project")]
    [HasPermission("Projects.Create")]
    public async Task<IActionResult> GenerateProject(Guid id, [FromBody] GenerateProjectInput? input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (po is null) return NotFound();
        if (po.ApprovalStatus != "Approved")
            return Conflict(new { message = "Only an approved purchase order can generate a project." });
        if (await db.Projects.AnyAsync(p => p.PurchaseOrderId == id, ct))
            return Conflict(new { message = "A project has already been generated from this purchase order." });

        var branchId = po.BranchId ?? tenant.BranchId ?? await db.Branches.Select(b => (Guid?)b.Id).FirstOrDefaultAsync(ct);
        if (branchId is null)
            return BadRequest(new { message = "Create a branch before generating a project." });

        var stages = await db.WorkflowStages.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Sequence).ToListAsync(ct);
        if (stages.Count == 0) return BadRequest(new { message = "No workflow stages are configured." });

        var project = new Project
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, BranchId = branchId.Value,
            CustomerId = po.CustomerId, PurchaseOrderId = po.Id,
            Code = await NextProjectCodeAsync(ct),
            Name = string.IsNullOrWhiteSpace(po.ProjectName) ? po.PoNumber : po.ProjectName,
            ManagerId = input?.ManagerId,
            StartDate = input?.StartDate ?? DateTime.UtcNow.Date,
            ExpectedCompletionDate = po.DeliveryDate ?? DateTime.UtcNow.Date.AddDays(90),
            Quantity = po.Quantity, Value = po.Value,
            Priority = string.IsNullOrWhiteSpace(input?.Priority) ? "Normal" : input!.Priority!,
            Status = "Draft", ProgressPercent = 0,
            CreatedBy = tenant.UserId.Value, CreatedAtUtc = DateTime.UtcNow
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Projects.Add(project);

        foreach (var stage in stages)
        {
            db.ProjectStages.Add(new ProjectStage
            {
                Id = Guid.NewGuid(), TenantId = project.TenantId, ProjectId = project.Id,
                WorkflowStageId = stage.Id, Name = stage.Name, Sequence = stage.Sequence,
                DepartmentId = stage.DepartmentId, Status = "NotStarted", ProgressPercent = 0,
                RequiresApproval = stage.RequiresApproval
            });
        }

        await audit.WriteAsync("CREATE", "Project", project.Id.ToString(), null,
            new { project.Code, project.Name, project.Status, PurchaseOrder = po.PoNumber }, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return CreatedAtAction("GetById", "Projects", new { id = project.Id }, new { project.Id, project.Code, project.Name });
    }

    public record GenerateProjectInput(Guid? ManagerId, DateTime? StartDate, string? Priority);

    private async Task<string> NextProjectCodeAsync(CancellationToken ct)
    {
        var count = await db.Projects.IgnoreQueryFilters().CountAsync(ct);
        for (var i = 1; i < 100000; i++)
        {
            var code = $"PRJ-{(count + i):0000}";
            if (!await db.Projects.IgnoreQueryFilters().AnyAsync(p => p.Code == code, ct)) return code;
        }
        return $"PRJ-{Guid.NewGuid():N}"[..16];
    }
}

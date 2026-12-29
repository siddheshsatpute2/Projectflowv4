using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

/// <summary>Procurement: requisition → RFQ → vendor quotations (award) → goods receipt note.</summary>
[ApiController]
[Route("api/procurement")]
public class ProcurementController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit, SettingsService settings) : ControllerBase
{
    public record RequisitionInput(Guid ProjectId, DateTime? RequiredByDate, string? Remarks);
    public record RequisitionLineInput(string ItemCode, string Description, decimal Quantity, string? Unit, decimal EstimatedPrice);
    public record ReasonInput(string? Reason);

    public record RfqInput(Guid ProjectId, Guid? RequisitionId, string Title, DateTime? DueDate);
    public record QuotationInput(Guid VendorId, decimal Amount, int? DeliveryDays, DateTime? ValidUntil, string? Notes);

    public record GrnInput(Guid ProjectId, Guid? PurchaseOrderId, DateTime? ReceivedDate, string? Remarks);

    // ── Requisitions ──────────────────────────────────────────────────────────

    [HttpGet("requisitions")]
    [HasPermission("Procurement.View")]
    public async Task<IActionResult> Requisitions([FromQuery] Guid? projectId, CancellationToken ct)
    {
        var query = db.PurchaseRequisitions.AsNoTracking().AsQueryable();
        if (projectId is not null) query = query.Where(r => r.ProjectId == projectId);

        var items = await query.OrderByDescending(r => r.CreatedAtUtc).Take(200).ToListAsync(ct);
        var ids = items.Select(r => r.Id).ToList();
        var lineCounts = await db.RequisitionLines.AsNoTracking().Where(l => ids.Contains(l.RequisitionId))
            .GroupBy(l => l.RequisitionId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var projectIds = items.Select(r => r.ProjectId).Distinct().ToList();
        var projects = await db.Projects.AsNoTracking().Where(p => projectIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Code, p.Name }).ToListAsync(ct);

        return Ok(items.Select(r => new
        {
            r.Id, r.ProjectId, r.Number, r.RequiredByDate, r.Status, r.Remarks, r.CreatedAtUtc,
            lineCount = lineCounts.FirstOrDefault(l => l.Key == r.Id)?.Count ?? 0,
            projectName = projects.FirstOrDefault(p => p.Id == r.ProjectId)?.Name
        }));
    }

    [HttpGet("requisitions/{id:guid}")]
    [HasPermission("Procurement.View")]
    public async Task<IActionResult> Requisition(Guid id, CancellationToken ct)
    {
        var requisition = await db.PurchaseRequisitions.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
        if (requisition is null) return NotFound();
        var lines = await db.RequisitionLines.AsNoTracking().Where(l => l.RequisitionId == id)
            .OrderBy(l => l.LineNumber).ToListAsync(ct);
        return Ok(new { requisition, lines });
    }

    [HttpPost("requisitions")]
    [HasPermission("Procurement.Create")]
    public async Task<IActionResult> CreateRequisition(RequisitionInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (!await db.Projects.AnyAsync(p => p.Id == input.ProjectId, ct)) return BadRequest(new { message = "Project not found." });

        var requisition = new PurchaseRequisition
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.TenantId.Value,
            ProjectId = input.ProjectId,
            Number = await NextNumberAsync("PR", ct),
            RequiredByDate = input.RequiredByDate,
            Remarks = input.Remarks,
            Status = "Draft",
            RequestedBy = tenant.UserId.Value,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.PurchaseRequisitions.Add(requisition);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("CREATE", "PurchaseRequisition", requisition.Id.ToString(), null, new { requisition.Number }, ct);
        return Ok(requisition);
    }

    [HttpPost("requisitions/{id:guid}/lines")]
    [HasPermission("Procurement.Create")]
    public async Task<IActionResult> AddLine(Guid id, RequisitionLineInput input, CancellationToken ct)
    {
        var requisition = await db.PurchaseRequisitions.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (requisition is null) return NotFound();
        if (requisition.Status is "Approved" or "Rejected")
            return Conflict(new { message = $"A {requisition.Status} requisition cannot be changed." });
        if (string.IsNullOrWhiteSpace(input.Description) || input.Quantity <= 0)
            return BadRequest(new { message = "Description and a positive quantity are required." });

        var next = (await db.RequisitionLines.Where(l => l.RequisitionId == id).MaxAsync(l => (int?)l.LineNumber, ct) ?? 0) + 1;
        var line = new RequisitionLine
        {
            Id = Guid.NewGuid(),
            TenantId = requisition.TenantId,
            RequisitionId = id,
            LineNumber = next,
            ItemCode = input.ItemCode?.Trim() ?? "",
            Description = input.Description.Trim(),
            Quantity = input.Quantity,
            Unit = string.IsNullOrWhiteSpace(input.Unit) ? "Nos" : input.Unit!.Trim(),
            EstimatedPrice = input.EstimatedPrice
        };

        db.RequisitionLines.Add(line);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("CREATE", "RequisitionLine", line.Id.ToString(), null, new { line.Description, line.Quantity }, ct);
        return Ok(line);
    }

    [HttpPost("requisitions/{id:guid}/submit")]
    [HasPermission("Procurement.Create")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken ct)
    {
        var requisition = await db.PurchaseRequisitions.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (requisition is null) return NotFound();
        if (requisition.Status != "Draft") return Conflict(new { message = "Only a draft requisition can be submitted." });
        if (!await db.RequisitionLines.AnyAsync(l => l.RequisitionId == id, ct))
            return Conflict(new { message = "Add at least one line before submitting." });

        requisition.Status = "Submitted";
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("UPDATE", "PurchaseRequisition", id.ToString(), new { status = "Draft" }, new { requisition.Status }, ct);
        return Ok(new { requisition.Id, requisition.Status });
    }

    [HttpPost("requisitions/{id:guid}/approve")]
    [HasPermission("Procurement.Approve")]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct)
    {
        var requisition = await db.PurchaseRequisitions.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (requisition is null) return NotFound();
        if (requisition.Status != "Submitted") return Conflict(new { message = "Only a submitted requisition can be approved." });

        requisition.Status = "Approved";
        requisition.ApprovedBy = tenant.UserId;
        requisition.ApprovedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("APPROVE", "PurchaseRequisition", id.ToString(), null, new { requisition.Status }, ct);
        return Ok(new { requisition.Id, requisition.Status });
    }

    [HttpPost("requisitions/{id:guid}/reject")]
    [HasPermission("Procurement.Reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] ReasonInput? input, CancellationToken ct)
    {
        var requisition = await db.PurchaseRequisitions.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (requisition is null) return NotFound();
        if (requisition.Status != "Submitted") return Conflict(new { message = "Only a submitted requisition can be rejected." });

        requisition.Status = "Rejected";
        requisition.RejectionReason = string.IsNullOrWhiteSpace(input?.Reason) ? "Rejected" : input!.Reason;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("REJECT", "PurchaseRequisition", id.ToString(), null, new { requisition.Status }, ct);
        return Ok(new { requisition.Id, requisition.Status });
    }

    // ── RFQs and quotations ───────────────────────────────────────────────────

    [HttpGet("rfqs")]
    [HasPermission("Procurement.View")]
    public async Task<IActionResult> Rfqs(CancellationToken ct)
    {
        var items = await db.RequestForQuotations.AsNoTracking().OrderByDescending(r => r.CreatedAtUtc).Take(200).ToListAsync(ct);
        var ids = items.Select(r => r.Id).ToList();
        var counts = await db.SupplierQuotations.AsNoTracking().Where(q => ids.Contains(q.RfqId))
            .GroupBy(q => q.RfqId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);

        return Ok(items.Select(r => new
        {
            r.Id, r.ProjectId, r.RequisitionId, r.Number, r.Title, r.DueDate, r.Status, r.CreatedAtUtc,
            quotationCount = counts.FirstOrDefault(c => c.Key == r.Id)?.Count ?? 0
        }));
    }

    [HttpGet("rfqs/{id:guid}")]
    [HasPermission("Procurement.View")]
    public async Task<IActionResult> Rfq(Guid id, CancellationToken ct)
    {
        var rfq = await db.RequestForQuotations.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rfq is null) return NotFound();

        var quotations = await db.SupplierQuotations.AsNoTracking().Where(q => q.RfqId == id)
            .OrderBy(q => q.Amount).ToListAsync(ct);
        var vendorIds = quotations.Select(q => q.VendorId).Distinct().ToList();
        var vendors = await db.Vendors.AsNoTracking().Where(v => vendorIds.Contains(v.Id))
            .Select(v => new { v.Id, v.Name, v.Code }).ToListAsync(ct);

        return Ok(new
        {
            rfq,
            quotations = quotations.Select(q => new
            {
                q.Id, q.VendorId, q.Amount, q.DeliveryDays, q.ValidUntil, q.Notes, q.Status, q.ReceivedAtUtc,
                vendorName = vendors.FirstOrDefault(v => v.Id == q.VendorId)?.Name
            })
        });
    }

    [HttpPost("rfqs")]
    [HasPermission("Procurement.Create")]
    public async Task<IActionResult> CreateRfq(RfqInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (!await db.Projects.AnyAsync(p => p.Id == input.ProjectId, ct)) return BadRequest(new { message = "Project not found." });
        if (string.IsNullOrWhiteSpace(input.Title)) return BadRequest(new { message = "Title is required." });

        var rfq = new RequestForQuotation
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.TenantId.Value,
            ProjectId = input.ProjectId,
            RequisitionId = input.RequisitionId,
            Number = await NextNumberAsync("RFQ", ct),
            Title = input.Title.Trim(),
            DueDate = input.DueDate,
            Status = "Open",
            CreatedBy = tenant.UserId.Value,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.RequestForQuotations.Add(rfq);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("CREATE", "RequestForQuotation", rfq.Id.ToString(), null, new { rfq.Number, rfq.Title }, ct);
        return Ok(rfq);
    }

    [HttpPost("rfqs/{id:guid}/quotations")]
    [HasPermission("Procurement.Create")]
    public async Task<IActionResult> AddQuotation(Guid id, QuotationInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null) return Unauthorized();
        var rfq = await db.RequestForQuotations.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rfq is null) return NotFound();
        if (rfq.Status == "Awarded") return Conflict(new { message = "This RFQ is already awarded." });
        if (!await db.Vendors.AnyAsync(v => v.Id == input.VendorId, ct)) return BadRequest(new { message = "Vendor not found." });
        if (input.Amount <= 0) return BadRequest(new { message = "Amount must be greater than zero." });

        var quotation = new SupplierQuotation
        {
            Id = Guid.NewGuid(),
            TenantId = rfq.TenantId,
            RfqId = id,
            VendorId = input.VendorId,
            Amount = input.Amount,
            DeliveryDays = input.DeliveryDays,
            ValidUntil = input.ValidUntil,
            Notes = input.Notes,
            Status = "Received",
            ReceivedAtUtc = DateTime.UtcNow
        };

        db.SupplierQuotations.Add(quotation);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("CREATE", "SupplierQuotation", quotation.Id.ToString(), null, new { quotation.Amount, quotation.VendorId }, ct);
        return Ok(quotation);
    }

    /// <summary>Awards the RFQ to one quotation — the others are marked Rejected.</summary>
    [HttpPost("rfqs/{id:guid}/quotations/{quotationId:guid}/select")]
    [HasPermission("Procurement.Approve")]
    public async Task<IActionResult> SelectQuotation(Guid id, Guid quotationId, CancellationToken ct)
    {
        var rfq = await db.RequestForQuotations.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rfq is null) return NotFound();
        if (rfq.Status == "Awarded") return Conflict(new { message = "This RFQ is already awarded." });

        var quotations = await db.SupplierQuotations.Where(q => q.RfqId == id).ToListAsync(ct);
        var chosen = quotations.FirstOrDefault(q => q.Id == quotationId);
        if (chosen is null) return NotFound();

        foreach (var quotation in quotations)
            quotation.Status = quotation.Id == quotationId ? "Selected" : "Rejected";
        rfq.Status = "Awarded";

        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("APPROVE", "RequestForQuotation", rfq.Id.ToString(), null,
            new { rfq.Status, selectedQuotationId = quotationId, chosen.Amount }, ct);

        return Ok(new { rfq.Id, rfq.Status, selectedQuotationId = quotationId });
    }

    // ── Goods receipt notes ───────────────────────────────────────────────────

    [HttpGet("grns")]
    [HasPermission("Procurement.View")]
    public async Task<IActionResult> Grns(CancellationToken ct)
    {
        var items = await db.GoodsReceiptNotes.AsNoTracking().OrderByDescending(g => g.CreatedAtUtc).Take(200).ToListAsync(ct);
        var projectIds = items.Select(g => g.ProjectId).Distinct().ToList();
        var projects = await db.Projects.AsNoTracking().Where(p => projectIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name }).ToListAsync(ct);

        return Ok(items.Select(g => new
        {
            g.Id, g.ProjectId, g.PurchaseOrderId, g.Number, g.ReceivedDate, g.Remarks, g.CreatedAtUtc,
            projectName = projects.FirstOrDefault(p => p.Id == g.ProjectId)?.Name
        }));
    }

    [HttpPost("grns")]
    [HasPermission("Procurement.Create")]
    public async Task<IActionResult> CreateGrn(GrnInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (!await db.Projects.AnyAsync(p => p.Id == input.ProjectId, ct)) return BadRequest(new { message = "Project not found." });

        var grn = new GoodsReceiptNote
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.TenantId.Value,
            ProjectId = input.ProjectId,
            PurchaseOrderId = input.PurchaseOrderId,
            Number = await NextNumberAsync("GRN", ct),
            ReceivedDate = input.ReceivedDate ?? DateTime.UtcNow,
            Remarks = input.Remarks,
            ReceivedBy = tenant.UserId.Value,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.GoodsReceiptNotes.Add(grn);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("CREATE", "GoodsReceiptNote", grn.Id.ToString(), null, new { grn.Number }, ct);
        return Ok(grn);
    }

    private async Task<string> NextNumberAsync(string prefix, CancellationToken ct)
    {
        var tenantId = tenant.TenantId;
        switch (prefix)
        {
            case "PR":
            {
                var prefix = await settings.GetAsync(tenantId, "Numbering.Requisition", "PR", ct);
                var count = await db.PurchaseRequisitions.IgnoreQueryFilters().CountAsync(r => r.TenantId == tenantId, ct);
                return $"{prefix}-{count + 1:0000}";
            }
            case "RFQ":
            {
                var prefix = await settings.GetAsync(tenantId, "Numbering.Rfq", "RFQ", ct);
                var count = await db.RequestForQuotations.IgnoreQueryFilters().CountAsync(r => r.TenantId == tenantId, ct);
                return $"{prefix}-{count + 1:0000}";
            }
            default:
            {
                var prefix = await settings.GetAsync(tenantId, "Numbering.Grn", "GRN", ct);
                var count = await db.GoodsReceiptNotes.IgnoreQueryFilters().CountAsync(g => g.TenantId == tenantId, ct);
                return $"{prefix}-{count + 1:0000}";
            }
        }
    }
}

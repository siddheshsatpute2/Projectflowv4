using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/invoices")]
public class InvoicesController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit) : ControllerBase
{
    public record InvoiceInput(Guid ProjectId, string InvoiceNumber, DateTime InvoiceDate, DateTime? DueDate,
        decimal SubTotal, decimal TaxPercent, string? Notes);

    public record PaymentInput(decimal Amount);

    [HttpGet]
    [HasPermission("Invoices.View")]
    public async Task<IActionResult> List([FromQuery] Guid? projectId, [FromQuery] string? status, CancellationToken ct)
    {
        var query = db.Invoices.AsNoTracking().AsQueryable();
        if (projectId is not null) query = query.Where(i => i.ProjectId == projectId);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(i => i.PaymentStatus == status);
        return Ok(await query.OrderByDescending(i => i.InvoiceDate).ToListAsync(ct));
    }

    [HttpGet("summary")]
    [HasPermission("Invoices.View")]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var invoices = await db.Invoices.AsNoTracking().Select(i => new { i.TotalAmount, i.AmountPaid, i.PaymentStatus }).ToListAsync(ct);
        return Ok(new
        {
            billed = invoices.Sum(i => i.TotalAmount),
            collected = invoices.Sum(i => i.AmountPaid),
            outstanding = invoices.Sum(i => i.TotalAmount - i.AmountPaid),
            count = invoices.Count,
            overdue = invoices.Count(i => i.PaymentStatus == "Overdue")
        });
    }

    [HttpPost]
    [HasPermission("Invoices.Create")]
    public async Task<IActionResult> Create(InvoiceInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        var project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == input.ProjectId, ct);
        if (project is null) return BadRequest(new { message = "Project not found." });
        if (string.IsNullOrWhiteSpace(input.InvoiceNumber)) return BadRequest(new { message = "Invoice number is required." });

        var number = input.InvoiceNumber.Trim().ToUpperInvariant();
        if (await db.Invoices.AnyAsync(i => i.InvoiceNumber == number, ct))
            return Conflict(new { message = "An invoice with this number already exists." });

        var taxAmount = Math.Round(input.SubTotal * input.TaxPercent / 100m, 2);
        var invoice = new Invoice
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, ProjectId = project.Id, CustomerId = project.CustomerId,
            InvoiceNumber = number, InvoiceDate = input.InvoiceDate, DueDate = input.DueDate,
            Currency = "INR", SubTotal = input.SubTotal, TaxPercent = input.TaxPercent, TaxAmount = taxAmount,
            TotalAmount = input.SubTotal + taxAmount, AmountPaid = 0, PaymentStatus = "Unpaid",
            Notes = input.Notes, CreatedBy = tenant.UserId.Value, CreatedAtUtc = DateTime.UtcNow
        };
        db.Invoices.Add(invoice);
        await audit.WriteAsync("CREATE", "Invoice", invoice.Id.ToString(), null, new { invoice.InvoiceNumber, invoice.TotalAmount }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(invoice);
    }

    [HttpPost("{id:guid}/payments")]
    [HasPermission("Invoices.Edit")]
    public async Task<IActionResult> RecordPayment(Guid id, PaymentInput input, CancellationToken ct)
    {
        var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (invoice is null) return NotFound();
        if (input.Amount <= 0) return BadRequest(new { message = "Payment amount must be greater than zero." });

        var old = new { invoice.AmountPaid, invoice.PaymentStatus };
        invoice.AmountPaid += input.Amount;
        invoice.PaymentStatus = invoice.AmountPaid >= invoice.TotalAmount ? "Paid" : "PartiallyPaid";

        await audit.WriteAsync("UPDATE", "Invoice", id.ToString(), old, new { invoice.AmountPaid, invoice.PaymentStatus }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { invoice.Id, invoice.AmountPaid, invoice.TotalAmount, invoice.PaymentStatus });
    }
}

[ApiController]
[Route("api/dispatches")]
public class DispatchesController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit) : ControllerBase
{
    public record DispatchInput(Guid ProjectId, string DispatchNumber, decimal Quantity, DateTime DispatchDate,
        string? TransportMode, string? VehicleNumber, string? TrackingNumber, string? DeliveryAddress, string? Notes);

    public record DispatchUpdateInput(string? DeliveryStatus, string? TrackingNumber, string? VehicleNumber, string? Notes);

    [HttpGet]
    [HasPermission("Dispatches.View")]
    public async Task<IActionResult> List([FromQuery] Guid? projectId, CancellationToken ct)
    {
        var query = db.Dispatches.AsNoTracking().AsQueryable();
        if (projectId is not null) query = query.Where(d => d.ProjectId == projectId);
        return Ok(await query.OrderByDescending(d => d.DispatchDate).ToListAsync(ct));
    }

    [HttpPost]
    [HasPermission("Dispatches.Create")]
    public async Task<IActionResult> Create(DispatchInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        var project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == input.ProjectId, ct);
        if (project is null) return BadRequest(new { message = "Project not found." });
        if (string.IsNullOrWhiteSpace(input.DispatchNumber)) return BadRequest(new { message = "Dispatch number is required." });

        var number = input.DispatchNumber.Trim().ToUpperInvariant();
        if (await db.Dispatches.AnyAsync(d => d.DispatchNumber == number, ct))
            return Conflict(new { message = "A dispatch with this number already exists." });

        var dispatch = new Dispatch
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, ProjectId = project.Id, CustomerId = project.CustomerId,
            DispatchNumber = number, Quantity = input.Quantity, DispatchDate = input.DispatchDate,
            TransportMode = input.TransportMode, VehicleNumber = input.VehicleNumber, TrackingNumber = input.TrackingNumber,
            DeliveryAddress = input.DeliveryAddress, DeliveryStatus = "Pending", Notes = input.Notes,
            CreatedBy = tenant.UserId.Value, CreatedAtUtc = DateTime.UtcNow
        };
        db.Dispatches.Add(dispatch);
        await audit.WriteAsync("CREATE", "Dispatch", dispatch.Id.ToString(), null, new { dispatch.DispatchNumber, dispatch.Quantity }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(dispatch);
    }

    [HttpPut("{id:guid}")]
    [HasPermission("Dispatches.Edit")]
    public async Task<IActionResult> Update(Guid id, DispatchUpdateInput input, CancellationToken ct)
    {
        var dispatch = await db.Dispatches.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (dispatch is null) return NotFound();

        var old = new { dispatch.DeliveryStatus, dispatch.TrackingNumber, dispatch.VehicleNumber };
        if (!string.IsNullOrWhiteSpace(input.DeliveryStatus)) dispatch.DeliveryStatus = input.DeliveryStatus!;
        if (input.TrackingNumber is not null) dispatch.TrackingNumber = input.TrackingNumber;
        if (input.VehicleNumber is not null) dispatch.VehicleNumber = input.VehicleNumber;
        if (input.Notes is not null) dispatch.Notes = input.Notes;

        await audit.WriteAsync("UPDATE", "Dispatch", id.ToString(), old, new { dispatch.DeliveryStatus, dispatch.TrackingNumber, dispatch.VehicleNumber }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(dispatch);
    }
}

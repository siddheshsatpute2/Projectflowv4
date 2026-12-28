using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/customers")]
public class CustomersController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit) : ControllerBase
{
    public record CustomerInput(
        string Code, string Name, string? ContactPerson, string? Email, string? Phone,
        string? AddressLine, string? City, string? State, string? PostalCode, string? Country,
        string? Gstin, string? Notes, string? Status);

    [HttpGet]
    [HasPermission("Customers.View")]
    public async Task<IActionResult> Get([FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = db.Customers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(c => c.Name.Contains(search) || c.Code.Contains(search) || (c.Email != null && c.Email.Contains(search)));
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(c => c.Status == status);

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(c => c.Name).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return Ok(new { items, total, page, pageSize });
    }

    [HttpGet("{id:guid}")]
    [HasPermission("Customers.View")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        if (customer is null) return NotFound();

        var projects = await db.Projects.AsNoTracking().Where(p => p.CustomerId == id).OrderByDescending(p => p.CreatedAtUtc).ToListAsync(ct);
        var orders = await db.PurchaseOrders.AsNoTracking().Where(p => p.CustomerId == id).OrderByDescending(p => p.PoDate).ToListAsync(ct);
        var outstanding = await db.Invoices.AsNoTracking().Where(i => i.CustomerId == id && i.PaymentStatus != "Paid")
            .SumAsync(i => i.TotalAmount - i.AmountPaid, ct);

        return Ok(new
        {
            customer,
            projects = projects.Select(p => new { p.Id, p.Code, p.Name, p.Status, p.ProgressPercent, p.ExpectedCompletionDate }),
            purchaseOrders = orders.Select(p => new { p.Id, p.PoNumber, p.PoDate, p.Value, p.ApprovalStatus, p.ConfirmationStatus }),
            outstandingBalance = outstanding
        });
    }

    [HttpPost]
    [HasPermission("Customers.Create")]
    public async Task<IActionResult> Create(CustomerInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(input.Code) || string.IsNullOrWhiteSpace(input.Name))
            return BadRequest(new { message = "Code and name are required." });

        var code = input.Code.Trim().ToUpperInvariant();
        if (await db.Customers.AnyAsync(c => c.Code == code, ct))
            return Conflict(new { message = "A customer with this code already exists." });

        var entity = new Customer
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, Code = code, Name = input.Name.Trim(),
            ContactPerson = input.ContactPerson, Email = input.Email, Phone = input.Phone,
            AddressLine = input.AddressLine, City = input.City, State = input.State, PostalCode = input.PostalCode,
            Country = input.Country, Gstin = input.Gstin, Notes = input.Notes,
            Status = string.IsNullOrWhiteSpace(input.Status) ? "Active" : input.Status!,
            CreatedBy = tenant.UserId.Value, CreatedAtUtc = DateTime.UtcNow
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Customers.Add(entity);
        await audit.WriteAsync("CREATE", "Customer", entity.Id.ToString(), null, entity, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = entity.Id }, entity);
    }

    [HttpPut("{id:guid}")]
    [HasPermission("Customers.Edit")]
    public async Task<IActionResult> Update(Guid id, CustomerInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        var entity = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (entity is null) return NotFound();

        if (string.IsNullOrWhiteSpace(input.Code) || string.IsNullOrWhiteSpace(input.Name))
            return BadRequest(new { message = "Code and name are required." });

        var code = input.Code.Trim().ToUpperInvariant();
        if (await db.Customers.AnyAsync(c => c.Code == code && c.Id != id, ct))
            return Conflict(new { message = "Another customer already uses this code." });

        var old = new { entity.Code, entity.Name, entity.ContactPerson, entity.Email, entity.Phone, entity.AddressLine, entity.City, entity.State, entity.PostalCode, entity.Country, entity.Gstin, entity.Notes, entity.Status };

        entity.Code = code;
        entity.Name = input.Name.Trim();
        entity.ContactPerson = input.ContactPerson;
        entity.Email = input.Email;
        entity.Phone = input.Phone;
        entity.AddressLine = input.AddressLine;
        entity.City = input.City;
        entity.State = input.State;
        entity.PostalCode = input.PostalCode;
        entity.Country = input.Country;
        entity.Gstin = input.Gstin;
        entity.Notes = input.Notes;
        entity.Status = string.IsNullOrWhiteSpace(input.Status) ? entity.Status : input.Status!;
        entity.UpdatedBy = tenant.UserId;
        entity.UpdatedAtUtc = DateTime.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await audit.WriteAsync("UPDATE", "Customer", id.ToString(), old,
            new { entity.Code, entity.Name, entity.ContactPerson, entity.Email, entity.Phone, entity.AddressLine, entity.City, entity.State, entity.PostalCode, entity.Country, entity.Gstin, entity.Notes, entity.Status }, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(entity);
    }

    [HttpDelete("{id:guid}")]
    [HasPermission("Customers.Delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        var entity = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (entity is null) return NotFound();

        var old = new { entity.Code, entity.Name, entity.Status };
        entity.IsDeleted = true;
        entity.Status = "Inactive";
        entity.UpdatedBy = tenant.UserId;
        entity.UpdatedAtUtc = DateTime.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await audit.WriteAsync("DELETE", "Customer", id.ToString(), old, new { entity.Code, entity.Name, entity.Status }, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}

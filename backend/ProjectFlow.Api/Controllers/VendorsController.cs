using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/vendors")]
public class VendorsController(
    ProjectFlowDbContext db,
    ITenantContext tenant,
    IAuditWriter audit,
    IPermissionService permissions) : ControllerBase
{
    public record VendorInput(
        string Code, string Name, string? Gstin, string? Pan, string? ContactPerson, string? Email, string? Phone,
        string? AddressLine, string? City, string? State, string? Country, string? PostalCode,
        string? BankDetails, string? PaymentTerms, string? Currency, string? Category, decimal Rating, string? Status);

    [HttpGet]
    [HasPermission("Vendors.View")]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = db.Vendors.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(v => v.Name.Contains(search) || v.Code.Contains(search) || (v.Email != null && v.Email.Contains(search)));
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(v => v.Status == status);

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(v => v.Name).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return Ok(new { items, total, page, pageSize });
    }

    [HttpGet("{id:guid}")]
    [HasPermission("Vendors.View")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var vendor = await db.Vendors.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id, ct);
        if (vendor is null) return NotFound();

        // Bank details are restricted: only users allowed to approve vendors see them.
        if (!await permissions.HasPermissionAsync("Vendors.Approve", ct))
            vendor.BankDetails = null;

        return Ok(vendor);
    }

    [HttpPost]
    [HasPermission("Vendors.Create")]
    public async Task<IActionResult> Create(VendorInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(input.Code) || string.IsNullOrWhiteSpace(input.Name))
            return BadRequest(new { message = "Code and name are required." });

        var code = input.Code.Trim().ToUpperInvariant();
        if (await db.Vendors.AnyAsync(v => v.Code == code, ct))
            return Conflict(new { message = "A vendor with this code already exists." });

        var vendor = new Vendor
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.TenantId.Value,
            Code = code,
            Name = input.Name.Trim(),
            Gstin = input.Gstin,
            Pan = input.Pan,
            ContactPerson = input.ContactPerson,
            Email = input.Email,
            Phone = input.Phone,
            AddressLine = input.AddressLine,
            City = input.City,
            State = input.State,
            Country = input.Country,
            PostalCode = input.PostalCode,
            BankDetails = input.BankDetails,
            PaymentTerms = input.PaymentTerms,
            Currency = string.IsNullOrWhiteSpace(input.Currency) ? "INR" : input.Currency!,
            Category = string.IsNullOrWhiteSpace(input.Category) ? "General" : input.Category!,
            Rating = Math.Clamp(input.Rating, 0, 5),
            Status = "Pending",
            CreatedBy = tenant.UserId.Value,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.Vendors.Add(vendor);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("CREATE", "Vendor", vendor.Id.ToString(), null,
            new { vendor.Code, vendor.Name, vendor.Status }, ct);

        return CreatedAtAction(nameof(GetById), new { id = vendor.Id }, vendor);
    }

    [HttpPut("{id:guid}")]
    [HasPermission("Vendors.Edit")]
    public async Task<IActionResult> Update(Guid id, VendorInput input, CancellationToken ct)
    {
        if (tenant.UserId is null) return Unauthorized();
        var vendor = await db.Vendors.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (vendor is null) return NotFound();
        if (string.IsNullOrWhiteSpace(input.Name)) return BadRequest(new { message = "Name is required." });

        var old = new { vendor.Name, vendor.Gstin, vendor.ContactPerson, vendor.Email, vendor.Phone, vendor.Category, vendor.Rating };

        vendor.Name = input.Name.Trim();
        vendor.Gstin = input.Gstin;
        vendor.Pan = input.Pan;
        vendor.ContactPerson = input.ContactPerson;
        vendor.Email = input.Email;
        vendor.Phone = input.Phone;
        vendor.AddressLine = input.AddressLine;
        vendor.City = input.City;
        vendor.State = input.State;
        vendor.Country = input.Country;
        vendor.PostalCode = input.PostalCode;
        vendor.PaymentTerms = input.PaymentTerms;
        vendor.Currency = string.IsNullOrWhiteSpace(input.Currency) ? "INR" : input.Currency!;
        vendor.Category = string.IsNullOrWhiteSpace(input.Category) ? "General" : input.Category!;
        vendor.Rating = Math.Clamp(input.Rating, 0, 5);
        if (!string.IsNullOrWhiteSpace(input.BankDetails)) vendor.BankDetails = input.BankDetails;
        vendor.UpdatedBy = tenant.UserId;
        vendor.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("UPDATE", "Vendor", vendor.Id.ToString(), old,
            new { vendor.Name, vendor.Gstin, vendor.ContactPerson, vendor.Email, vendor.Phone, vendor.Category, vendor.Rating }, ct);

        return Ok(vendor);
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission("Vendors.Approve")]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct)
    {
        var vendor = await db.Vendors.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (vendor is null) return NotFound();
        vendor.Status = "Approved";
        vendor.UpdatedBy = tenant.UserId;
        vendor.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("APPROVE", "Vendor", vendor.Id.ToString(), new { status = "Pending" }, new { vendor.Status }, ct);
        return Ok(new { vendor.Id, vendor.Status });
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission("Vendors.Approve")]
    public async Task<IActionResult> Reject(Guid id, CancellationToken ct)
    {
        var vendor = await db.Vendors.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (vendor is null) return NotFound();
        vendor.Status = "Rejected";
        vendor.UpdatedBy = tenant.UserId;
        vendor.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("REJECT", "Vendor", vendor.Id.ToString(), null, new { vendor.Status }, ct);
        return Ok(new { vendor.Id, vendor.Status });
    }

    [HttpPost("{id:guid}/deactivate")]
    [HasPermission("Vendors.Edit")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        var vendor = await db.Vendors.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (vendor is null) return NotFound();
        vendor.Status = "Inactive";
        vendor.UpdatedBy = tenant.UserId;
        vendor.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("UPDATE", "Vendor", vendor.Id.ToString(), null, new { vendor.Status }, ct);
        return Ok(new { vendor.Id, vendor.Status });
    }

    [HttpDelete("{id:guid}")]
    [HasPermission("Vendors.Delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var vendor = await db.Vendors.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (vendor is null) return NotFound();
        vendor.IsDeleted = true;
        vendor.UpdatedBy = tenant.UserId;
        vendor.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("DELETE", "Vendor", vendor.Id.ToString(), new { vendor.Code, vendor.Name }, null, ct);
        return NoContent();
    }
}

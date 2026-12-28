using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

/// <summary>Global search: customers, vendors, projects and purchase orders — only the ones the user may view.</summary>
[ApiController]
[Route("api/search")]
public class SearchController(ProjectFlowDbContext db, ITenantContext tenant, IPermissionService permissions) : ControllerBase
{
    public record CustomerHit(Guid Id, string Name, string Code);
    public record VendorHit(Guid Id, string Name, string Code);
    public record ProjectHit(Guid Id, string Code, string Name);
    public record PoHit(Guid Id, string PoNumber, string ProjectName);

    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] string? q, CancellationToken ct)
    {
        if (tenant.UserId is null) return Unauthorized();
        var term = (q ?? string.Empty).Trim();

        if (term.Length < 2)
            return Ok(new
            {
                customers = Array.Empty<CustomerHit>(),
                vendors = Array.Empty<VendorHit>(),
                projects = Array.Empty<ProjectHit>(),
                purchaseOrders = Array.Empty<PoHit>()
            });

        var customers = await permissions.HasPermissionAsync("Customers.View", ct)
            ? await db.Customers.AsNoTracking()
                .Where(c => c.Name.Contains(term) || c.Code.Contains(term))
                .OrderBy(c => c.Name).Take(5)
                .Select(c => new CustomerHit(c.Id, c.Name, c.Code)).ToListAsync(ct)
            : new List<CustomerHit>();

        var vendors = await permissions.HasPermissionAsync("Vendors.View", ct)
            ? await db.Vendors.AsNoTracking()
                .Where(v => v.Name.Contains(term) || v.Code.Contains(term))
                .OrderBy(v => v.Name).Take(5)
                .Select(v => new VendorHit(v.Id, v.Name, v.Code)).ToListAsync(ct)
            : new List<VendorHit>();

        var projects = await permissions.HasPermissionAsync("Projects.View", ct)
            ? await db.Projects.AsNoTracking()
                .Where(p => p.Name.Contains(term) || p.Code.Contains(term))
                .OrderByDescending(p => p.CreatedAtUtc).Take(5)
                .Select(p => new ProjectHit(p.Id, p.Code, p.Name)).ToListAsync(ct)
            : new List<ProjectHit>();

        var purchaseOrders = await permissions.HasPermissionAsync("PurchaseOrders.View", ct)
            ? await db.PurchaseOrders.AsNoTracking()
                .Where(p => p.PoNumber.Contains(term) || p.ProjectName.Contains(term))
                .OrderByDescending(p => p.PoDate).Take(5)
                .Select(p => new PoHit(p.Id, p.PoNumber, p.ProjectName)).ToListAsync(ct)
            : new List<PoHit>();

        return Ok(new { customers, vendors, projects, purchaseOrders });
    }
}

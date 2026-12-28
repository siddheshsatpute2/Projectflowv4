using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/roles")]
public class RolesController(
    ProjectFlowDbContext db,
    RoleManager<ApplicationRole> roleManager,
    ITenantContext tenant,
    IAuditWriter audit) : ControllerBase
{
    public record RoleInput(string Name, string? Description, List<int>? PermissionIds);
    public record RolePermissionsInput(List<int> PermissionIds);

    [HttpGet]
    [HasPermission("Roles.View")]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var roles = await db.Roles.AsNoTracking()
            .Where(r => r.TenantId == null || r.TenantId == tenant.TenantId)
            .OrderBy(r => r.Name)
            .ToListAsync(ct);

        var roleIds = roles.Select(r => r.Id).ToList();
        var grants = await db.RolePermissions.AsNoTracking()
            .Where(rp => roleIds.Contains(rp.RoleId))
            .ToListAsync(ct);

        return Ok(roles.Select(r => new
        {
            r.Id, r.Name, r.Description, r.IsSystem, r.TenantId,
            permissionIds = grants.Where(g => g.RoleId == r.Id).Select(g => g.PermissionId).ToList()
        }));
    }

    [HttpGet("/api/permissions")]
    [HasPermission("Roles.View")]
    public async Task<IActionResult> Permissions(CancellationToken ct)
        => Ok(await db.Permissions.AsNoTracking().OrderBy(p => p.Module).ThenBy(p => p.Action)
            .Select(p => new { p.Id, p.Module, p.Action }).ToListAsync(ct));

    [HttpPost]
    [HasPermission("Roles.Create")]
    public async Task<IActionResult> Create(RoleInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(input.Name)) return BadRequest(new { message = "Role name is required." });

        var name = input.Name.Trim();
        if (await db.Roles.AnyAsync(r => r.Name == name && (r.TenantId == null || r.TenantId == tenant.TenantId), ct))
            return Conflict(new { message = "A role with this name already exists." });

        var role = new ApplicationRole
        {
            Id = Guid.NewGuid(), Name = name, NormalizedName = name.ToUpperInvariant(),
            TenantId = tenant.TenantId, Description = input.Description, IsSystem = false
        };
        db.Roles.Add(role);
        await db.SaveChangesAsync(ct);

        if (input.PermissionIds is { Count: > 0 })
        {
            var validIds = await db.Permissions.Where(p => input.PermissionIds.Contains(p.Id)).Select(p => p.Id).ToListAsync(ct);
            db.RolePermissions.AddRange(validIds.Select(id => new RolePermission { RoleId = role.Id, PermissionId = id }));
            await db.SaveChangesAsync(ct);
        }

        await audit.WriteAsync("CREATE", "Role", role.Id.ToString(), null, new { role.Name, input.PermissionIds }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { role.Id, role.Name, role.Description, role.IsSystem });
    }

    [HttpPut("{id:guid}/permissions")]
    [HasPermission("Roles.Manage")]
    public async Task<IActionResult> SetPermissions(Guid id, RolePermissionsInput input, CancellationToken ct)
    {
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == id && r.TenantId == tenant.TenantId, ct);
        if (role is null) return NotFound(new { message = "Role not found, or it is a system role that cannot be edited." });
        if (role.IsSystem) return BadRequest(new { message = "System roles cannot be modified." });

        var existing = await db.RolePermissions.Where(rp => rp.RoleId == id).ToListAsync(ct);
        db.RolePermissions.RemoveRange(existing);

        var validIds = await db.Permissions.Where(p => input.PermissionIds.Contains(p.Id)).Select(p => p.Id).ToListAsync(ct);
        db.RolePermissions.AddRange(validIds.Select(pid => new RolePermission { RoleId = id, PermissionId = pid }));

        await audit.WriteAsync("PERMISSION_CHANGE", "Role", id.ToString(), existing.Select(e => e.PermissionId), validIds, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { roleId = id, permissionIds = validIds });
    }

    [HttpDelete("{id:guid}")]
    [HasPermission("Roles.Delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == id && r.TenantId == tenant.TenantId, ct);
        if (role is null) return NotFound();
        if (role.IsSystem) return BadRequest(new { message = "System roles cannot be deleted." });

        if (await db.UserRoles.AnyAsync(ur => ur.RoleId == id))
            return Conflict(new { message = "This role is assigned to users. Reassign them first." });

        db.RolePermissions.RemoveRange(db.RolePermissions.Where(rp => rp.RoleId == id));
        db.Roles.Remove(role);
        await audit.WriteAsync("DELETE", "Role", id.ToString(), null, new { role.Name }, ct);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}

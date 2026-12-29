using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/users")]
public class UsersController(
    ProjectFlowDbContext db,
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    ITenantContext tenant,
    IAuditWriter audit) : ControllerBase
{
    public record UserInput(string Email, string? Password, string FullName, string? Role, Guid? BranchId, Guid? DepartmentId, bool? IsActive);
    public record PermissionOverrideInput(int PermissionId, bool IsGranted);

    private bool IsBranchScoped => User.IsInRole("BranchAdmin") && !User.IsInRole("CompanyAdmin") && !User.IsInRole("SuperAdmin");

    [HttpGet]
    [HasPermission("Users.View")]
    public async Task<IActionResult> List([FromQuery] string? search, CancellationToken ct)
    {
        if (tenant.TenantId is null) return Unauthorized();

        var query = db.Users.AsNoTracking().Where(u => u.TenantId == tenant.TenantId && !u.IsDeleted);
        if (IsBranchScoped && tenant.BranchId is not null)
            query = query.Where(u => u.BranchId == tenant.BranchId);
        if (tenant.IsDepartmentScoped && tenant.DepartmentId is not null)
            query = query.Where(u => u.DepartmentId == tenant.DepartmentId);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(u => u.Email!.Contains(search) || u.FullName.Contains(search));

        var users = await query.OrderBy(u => u.FullName).ToListAsync(ct);
        var userIds = users.Select(u => u.Id).ToList();

        var roleRows = await (
            from ur in db.UserRoles
            join r in db.Roles on ur.RoleId equals r.Id
            where userIds.Contains(ur.UserId)
            select new { ur.UserId, r.Name }).ToListAsync(ct);

        return Ok(users.Select(u => new
        {
            u.Id, u.Email, u.FullName, u.BranchId, u.DepartmentId, u.IsActive, u.CreatedAtUtc, u.LastLoginAtUtc,
            roles = roleRows.Where(r => r.UserId == u.Id).Select(r => r.Name).ToList()
        }));
    }

    [HttpPost]
    [HasPermission("Users.Create")]
    public async Task<IActionResult> Create(UserInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(input.Email) || string.IsNullOrWhiteSpace(input.Password))
            return BadRequest(new { message = "Email and password are required." });

        var role = string.IsNullOrWhiteSpace(input.Role) ? "Employee" : input.Role!;
        if (role == "CompanyAdmin" || role == "SuperAdmin")
            return BadRequest(new { message = $"The {role} role cannot be assigned from this screen." });
        if (!await roleManager.RoleExistsAsync(role))
            return BadRequest(new { message = $"Role '{role}' does not exist." });
        if (role == "DepartmentAdmin" && input.DepartmentId is null)
            return BadRequest(new { message = "A Department Admin must be assigned to a department." });

        // Seat limit of the company's plan
        var company = await db.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == tenant.TenantId, ct);
        if (company?.SeatLimit is int seatLimit)
        {
            var used = await db.Users.CountAsync(u => u.TenantId == tenant.TenantId && !u.IsDeleted, ct);
            if (used >= seatLimit)
                return BadRequest(new { message = $"Seat limit reached ({seatLimit} users). Contact the platform administrator." });
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = input.Email.Trim(),
            Email = input.Email.Trim(),
            EmailConfirmed = true,
            FullName = input.FullName?.Trim() ?? input.Email.Trim(),
            TenantId = tenant.TenantId,
            BranchId = input.BranchId,
            DepartmentId = input.DepartmentId,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, input.Password!);
        if (!result.Succeeded) return BadRequest(new { message = string.Join(" ", result.Errors.Select(e => e.Description)) });

        await userManager.AddToRoleAsync(user, role);
        await audit.WriteAsync("CREATE", "User", user.Id.ToString(), null, new { user.Email, user.FullName, Role = role }, ct);
        await db.SaveChangesAsync(ct);

        return Ok(new { user.Id, user.Email, user.FullName, role });
    }

    [HttpPut("{id:guid}")]
    [HasPermission("Users.Edit")]
    public async Task<IActionResult> Update(Guid id, UserInput input, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == tenant.TenantId && !u.IsDeleted, ct);
        if (user is null) return NotFound();

        var old = new { user.FullName, user.BranchId, user.DepartmentId, user.IsActive };
        user.FullName = input.FullName?.Trim() ?? user.FullName;
        user.BranchId = input.BranchId;
        user.DepartmentId = input.DepartmentId;
        if (input.IsActive is not null) user.IsActive = input.IsActive.Value;

        if (!string.IsNullOrWhiteSpace(input.Role) && input.Role != "CompanyAdmin" && input.Role != "SuperAdmin"
            && await roleManager.RoleExistsAsync(input.Role!))
        {
            var currentRoles = await userManager.GetRolesAsync(user);
            if (!currentRoles.Contains(input.Role!))
            {
                await userManager.RemoveFromRolesAsync(user, currentRoles);
                await userManager.AddToRoleAsync(user, input.Role!);
            }
        }

        await audit.WriteAsync("UPDATE", "User", id.ToString(), old, new { user.FullName, user.BranchId, user.DepartmentId, user.IsActive }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { user.Id, user.Email, user.FullName, user.BranchId, user.DepartmentId, user.IsActive });
    }

    [HttpPost("{id:guid}/deactivate")]
    [HasPermission("Users.Edit")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == tenant.TenantId && !u.IsDeleted, ct);
        if (user is null) return NotFound();
        user.IsActive = false;
        await audit.WriteAsync("UPDATE", "User", id.ToString(), null, new { user.IsActive }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { user.Id, user.IsActive });
    }

    [HttpPost("{id:guid}/activate")]
    [HasPermission("Users.Edit")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == tenant.TenantId && !u.IsDeleted, ct);
        if (user is null) return NotFound();
        user.IsActive = true;
        await audit.WriteAsync("UPDATE", "User", id.ToString(), null, new { user.IsActive }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { user.Id, user.IsActive });
    }

    [HttpGet("{id:guid}/permissions")]
    [HasPermission("Users.View")]
    public async Task<IActionResult> GetPermissions(Guid id, CancellationToken ct)
    {
        var overrides = await db.UserPermissions.AsNoTracking().Where(p => p.UserId == id).ToListAsync(ct);
        return Ok(overrides.Select(o => new { o.PermissionId, o.IsGranted }));
    }

    [HttpPost("{id:guid}/permissions")]
    [HasPermission("Users.Assign")]
    public async Task<IActionResult> SetPermissionOverride(Guid id, PermissionOverrideInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null) return Unauthorized();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == tenant.TenantId, ct);
        if (user is null) return NotFound();
        if (!await db.Permissions.AnyAsync(p => p.Id == input.PermissionId, ct)) return BadRequest(new { message = "Unknown permission." });

        var existing = await db.UserPermissions.FirstOrDefaultAsync(p => p.UserId == id && p.PermissionId == input.PermissionId, ct);
        if (existing is null)
        {
            db.UserPermissions.Add(new UserPermission
            {
                Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, UserId = id,
                PermissionId = input.PermissionId, IsGranted = input.IsGranted
            });
        }
        else
        {
            existing.IsGranted = input.IsGranted;
        }

        await audit.WriteAsync("PERMISSION_CHANGE", "UserPermission", $"{id}:{input.PermissionId}",
            null, new { UserId = id, input.PermissionId, input.IsGranted }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { userId = id, input.PermissionId, input.IsGranted });
    }

    [HttpDelete("{id:guid}/permissions/{permissionId:int}")]
    [HasPermission("Users.Assign")]
    public async Task<IActionResult> ClearPermissionOverride(Guid id, int permissionId, CancellationToken ct)
    {
        var existing = await db.UserPermissions.FirstOrDefaultAsync(p => p.UserId == id && p.PermissionId == permissionId, ct);
        if (existing is null) return NotFound();
        db.UserPermissions.Remove(existing);
        await audit.WriteAsync("PERMISSION_CHANGE", "UserPermission", $"{id}:{permissionId}", new { IsGranted = existing.IsGranted }, null, ct);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}

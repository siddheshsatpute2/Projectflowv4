using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

/// <summary>
/// Platform-level administrator accounts. A second ("backup") Super Admin can be created here so the
/// platform is never dependent on one person's credentials. Each account has its own login.
/// </summary>
[ApiController]
[Route("api/super-admins")]
[SuperAdminOnly]
public class SuperAdminsController(
    ProjectFlowDbContext db,
    UserManager<ApplicationUser> userManager,
    ITenantContext tenant,
    IAuditWriter audit) : ControllerBase
{
    public record SuperAdminInput(string Email, string Password, string? FullName);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var roleId = await db.Roles.Where(r => r.Name == "SuperAdmin").Select(r => r.Id).FirstOrDefaultAsync(ct);
        var userIds = await db.UserRoles.Where(ur => ur.RoleId == roleId).Select(ur => ur.UserId).ToListAsync(ct);

        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id) && !u.IsDeleted)
            .OrderBy(u => u.Email)
            .Select(u => new { u.Id, u.Email, u.FullName, u.IsActive, u.MfaEnabled, u.CreatedAtUtc, u.LastLoginAtUtc })
            .ToListAsync(ct);

        return Ok(users);
    }

    [HttpPost]
    public async Task<IActionResult> Create(SuperAdminInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Email) || string.IsNullOrWhiteSpace(input.Password))
            return BadRequest(new { message = "Email and password are required." });

        if (await userManager.FindByEmailAsync(input.Email.Trim()) is not null)
            return Conflict(new { message = "A user with this email already exists." });

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = input.Email.Trim(),
            Email = input.Email.Trim(),
            EmailConfirmed = true,
            FullName = string.IsNullOrWhiteSpace(input.FullName) ? "Super Admin" : input.FullName!.Trim(),
            TenantId = null,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, input.Password);
        if (!result.Succeeded) return BadRequest(new { message = string.Join(" ", result.Errors.Select(e => e.Description)) });

        await userManager.AddToRoleAsync(user, "SuperAdmin");
        await audit.WriteAsync("CREATE", "SuperAdmin", user.Id.ToString(), null, new { user.Email }, ct);
        await db.SaveChangesAsync(ct);

        return Ok(new { user.Id, user.Email, user.FullName });
    }

    [HttpPost("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        if (tenant.UserId == id)
            return BadRequest(new { message = "You cannot deactivate the account you are signed in with." });

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && !u.IsDeleted, ct);
        if (user is null) return NotFound();

        user.IsActive = false;
        await audit.WriteAsync("UPDATE", "SuperAdmin", id.ToString(), null, new { user.IsActive }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { user.Id, user.IsActive });
    }
}

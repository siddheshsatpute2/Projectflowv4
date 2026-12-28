using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Infrastructure;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

/// <summary>
/// Admin Management: every Super Admin account on the platform.
/// Accounts can come from superadmins.json (edited on GitHub) or be created here in the app.
/// </summary>
[ApiController]
[Route("api/super-admins")]
[SuperAdminOnly]
public class SuperAdminsController(
    ProjectFlowDbContext db,
    UserManager<ApplicationUser> userManager,
    ITenantContext tenant,
    IAuditWriter audit,
    SuperAdminDirectory directory) : ControllerBase
{
    public record SuperAdminInput(string Username, string Password, string? FullName);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var roleId = await db.Roles.Where(r => r.Name == "SuperAdmin").Select(r => r.Id).FirstOrDefaultAsync(ct);
        var userIds = await db.UserRoles.Where(ur => ur.RoleId == roleId).Select(ur => ur.UserId).ToListAsync(ct);

        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id) && !u.IsDeleted)
            .OrderBy(u => u.UserName)
            .ToListAsync(ct);

        var fileEntries = await directory.ReadAsync(ct);

        var items = new List<object>();

        foreach (var user in users)
        {
            var fileEntry = fileEntries.FirstOrDefault(e =>
                string.Equals(e.Username, user.UserName, StringComparison.OrdinalIgnoreCase));

            items.Add(new
            {
                id = user.Id,
                username = user.UserName,
                email = user.Email,
                fullName = user.FullName,
                isActive = user.IsActive,
                mfaEnabled = user.MfaEnabled,
                lastLoginAtUtc = user.LastLoginAtUtc,
                source = fileEntry is not null ? "file" : "app",
                password = fileEntry?.Password
            });
        }

        // Entries in superadmins.json that do not exist yet (the API has not been restarted since the edit).
        foreach (var entry in fileEntries.Where(e =>
                     !users.Any(u => string.Equals(u.UserName, e.Username, StringComparison.OrdinalIgnoreCase))))
        {
            items.Add(new
            {
                id = (Guid?)null,
                username = entry.Username,
                email = entry.Username.Contains('@') ? entry.Username : null,
                fullName = entry.FullName,
                isActive = entry.Active,
                mfaEnabled = false,
                lastLoginAtUtc = (DateTime?)null,
                source = "file-pending",
                password = entry.Password
            });
        }

        return Ok(new { total = items.Count, items });
    }

    [HttpPost]
    public async Task<IActionResult> Create(SuperAdminInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Username) || string.IsNullOrWhiteSpace(input.Password))
            return BadRequest(new { message = "Username and password are required." });

        var username = input.Username.Trim();
        if (await userManager.FindByNameAsync(username) is not null)
            return Conflict(new { message = "A user with this username already exists." });

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = username,
            Email = username.Contains('@') ? username : null,
            EmailConfirmed = true,
            FullName = string.IsNullOrWhiteSpace(input.FullName) ? "Super Admin" : input.FullName!.Trim(),
            TenantId = null,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, input.Password);
        if (!result.Succeeded) return BadRequest(new { message = string.Join(" ", result.Errors.Select(e => e.Description)) });

        await userManager.AddToRoleAsync(user, "SuperAdmin");
        await audit.WriteAsync("CREATE", "SuperAdmin", user.Id.ToString(), null, new { Username = user.UserName }, ct);
        await db.SaveChangesAsync(ct);

        return Ok(new { user.Id, username = user.UserName, user.FullName });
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

    [HttpPost("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && !u.IsDeleted, ct);
        if (user is null) return NotFound();

        user.IsActive = true;
        await audit.WriteAsync("UPDATE", "SuperAdmin", id.ToString(), null, new { user.IsActive }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { user.Id, user.IsActive });
    }
}

using Microsoft.AspNetCore.Identity;
using ProjectFlow.Infrastructure.Models;

namespace ProjectFlow.Api.Infrastructure;

/// <summary>
/// Applies superadmins.json at start-up: every entry is created or updated as a SuperAdmin account
/// (username, password, name, active flag). Edit the file on GitHub, restart the API — done.
/// </summary>
public static class SuperAdminSync
{
    public static async Task SyncAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var directory = services.GetRequiredService<SuperAdminDirectory>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("SuperAdminSync");

        var entries = await directory.ReadAsync(ct);
        if (entries.Count == 0)
        {
            logger.LogWarning("superadmins.json has no usable entries; super admins were not synced.");
            return;
        }

        foreach (var entry in entries)
        {
            var username = entry.Username.Trim();
            var isEmail = username.Contains('@');

            var user = await userManager.FindByNameAsync(username)
                       ?? (isEmail ? await userManager.FindByEmailAsync(username) : null);

            if (user is null)
            {
                var created = new ApplicationUser
                {
                    Id = Guid.NewGuid(),
                    UserName = username,
                    Email = isEmail ? username : null,
                    EmailConfirmed = true,
                    FullName = string.IsNullOrWhiteSpace(entry.FullName) ? "Super Admin" : entry.FullName!.Trim(),
                    TenantId = null,
                    IsActive = entry.Active,
                    CreatedAtUtc = DateTime.UtcNow
                };

                var createResult = await userManager.CreateAsync(created, entry.Password);
                if (!createResult.Succeeded)
                {
                    logger.LogError("Super Admin {Username} was not created: {Errors}", username,
                        string.Join("; ", createResult.Errors.Select(e => e.Description)));
                    continue;
                }

                await userManager.AddToRoleAsync(created, "SuperAdmin");
                logger.LogInformation("Super Admin {Username} created from superadmins.json.", username);
                continue;
            }

            var changed = false;

            if (user.TenantId is not null) { user.TenantId = null; changed = true; }
            if (user.IsDeleted) { user.IsDeleted = false; changed = true; }
            if (user.IsActive != entry.Active) { user.IsActive = entry.Active; changed = true; }
            if (!string.IsNullOrWhiteSpace(entry.FullName) && user.FullName != entry.FullName) { user.FullName = entry.FullName!.Trim(); changed = true; }
            if (user.Email is null && isEmail) { user.Email = username; changed = true; }

            // Password in the file is the source of truth: reset it when it differs.
            if (!await userManager.CheckPasswordAsync(user, entry.Password))
            {
                var token = await userManager.GeneratePasswordResetTokenAsync(user);
                var reset = await userManager.ResetPasswordAsync(user, token, entry.Password);
                if (reset.Succeeded)
                {
                    logger.LogInformation("Super Admin {Username} password updated from superadmins.json.", username);
                }
                else
                {
                    logger.LogError("Password for Super Admin {Username} was not updated: {Errors}", username,
                        string.Join("; ", reset.Errors.Select(e => e.Description)));
                }
            }

            if (changed) await userManager.UpdateAsync(user);

            if (!await userManager.IsInRoleAsync(user, "SuperAdmin"))
                await userManager.AddToRoleAsync(user, "SuperAdmin");
        }
    }
}

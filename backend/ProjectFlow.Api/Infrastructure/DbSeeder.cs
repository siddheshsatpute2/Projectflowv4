using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Infrastructure;

/// <summary>
/// Idempotent startup seeding: permission catalogue, system roles and their default grants.
/// Business data (companies, customers, projects) is never seeded here.
/// </summary>
public static class DbSeeder
{
    public static readonly (string Name, string Department, bool RequiresApproval, decimal Weight)[] DefaultStages =
    [
        ("Design", "Design", false, 2),
        ("Design Approval Process", "Design", true, 1),
        ("Detailed Drawing", "Design", false, 2),
        ("Raw Material Procurement", "Purchase", false, 1),
        ("Material Inspection", "Quality", false, 1),
        ("Cutting", "Production", false, 1),
        ("Turning", "Production", false, 1),
        ("Milling", "Production", false, 1),
        ("Grinding", "Production", false, 1),
        ("Assembly", "Production", false, 2),
        ("Quality Inspection", "Quality", false, 1),
        ("Final Approval", "Management", true, 1),
        ("Billing", "Accounts", false, 1),
        ("Dispatch", "Dispatch", false, 1),
        ("Project Completion", "Management", false, 1)
    ];

    public static readonly string[] DefaultDepartments =
        ["Design", "Purchase", "Production", "Quality", "Accounts", "Dispatch", "Management"];

    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var db = services.GetRequiredService<ProjectFlowDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var config = services.GetRequiredService<IConfiguration>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        await EnsurePermissionsAsync(db, ct);
        await EnsureSystemRolesAsync(db, ct);
        await EnsureBootstrapSuperAdminAsync(userManager, config, logger, ct);
    }

    public static async Task EnsurePermissionsAsync(ProjectFlowDbContext db, CancellationToken ct = default)
    {
        var existing = await db.Permissions.AsNoTracking().Select(p => p.Module + "." + p.Action).ToListAsync(ct);
        var existingSet = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var added = false;
        foreach (var (module, action) in PermissionCatalogue.All())
        {
            if (existingSet.Contains($"{module}.{action}")) continue;
            db.Permissions.Add(new Permission { Module = module, Action = action, Description = $"{action} {module}" });
            added = true;
        }
        if (added) await db.SaveChangesAsync(ct);
    }

    public static async Task EnsureSystemRolesAsync(ProjectFlowDbContext db, CancellationToken ct = default)
    {
        var permissions = await db.Permissions.AsNoTracking().ToListAsync(ct);
        var permissionByName = permissions.ToDictionary(p => $"{p.Module}.{p.Action}", p => p.Id, StringComparer.OrdinalIgnoreCase);

        foreach (var roleName in PermissionCatalogue.SystemRoles)
        {
            var role = await db.Roles.FirstOrDefaultAsync(r => r.Name == roleName, ct);
            if (role is null)
            {
                role = new ApplicationRole { Id = Guid.NewGuid(), Name = roleName, NormalizedName = roleName.ToUpperInvariant(), IsSystem = true };
                db.Roles.Add(role);
                await db.SaveChangesAsync(ct);
            }

            var grantedIds = await db.RolePermissions.Where(rp => rp.RoleId == role.Id).Select(rp => rp.PermissionId).ToListAsync(ct);
            var granted = grantedIds.ToHashSet();

            foreach (var permissionName in PermissionCatalogue.DefaultsFor(roleName))
            {
                if (!permissionByName.TryGetValue(permissionName, out var permissionId)) continue;
                if (granted.Contains(permissionId)) continue;
                db.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permissionId });
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task EnsureBootstrapSuperAdminAsync(
        UserManager<ApplicationUser> userManager, IConfiguration config, ILogger logger, CancellationToken ct)
    {
        var email = config["Bootstrap:SuperAdminEmail"];
        var password = config["Bootstrap:SuperAdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null) return;

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = "Platform Super Admin",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            logger.LogError("Super Admin bootstrap failed: {Errors}", string.Join("; ", result.Errors.Select(e => e.Description)));
            return;
        }

        await userManager.AddToRoleAsync(user, "SuperAdmin");
        logger.LogInformation("Bootstrap Super Admin {Email} created.", email);
    }
}

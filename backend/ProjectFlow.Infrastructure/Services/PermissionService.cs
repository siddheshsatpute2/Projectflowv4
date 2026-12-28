using Microsoft.EntityFrameworkCore;
using ProjectFlow.Infrastructure.Models;

namespace ProjectFlow.Infrastructure.Services;

public interface IPermissionService
{
    Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetPermissionsAsync(Guid userId, CancellationToken ct = default);
}

public sealed class PermissionService(ProjectFlowDbContext db, ITenantContext tenant) : IPermissionService
{
    public async Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default)
    {
        if (tenant.UserId is null) return false;
        if (tenant.IsSuperAdmin) return true;
        var permissions = await GetPermissionsAsync(tenant.UserId.Value, ct);
        return permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<string>> GetPermissionsAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null || user.IsDeleted || !user.IsActive) return [];

        var roleNames = await (
            from ur in db.UserRoles
            join r in db.Roles on ur.RoleId equals r.Id
            where ur.UserId == userId
            select r.Name).ToListAsync(ct);

        if (roleNames.Any(r => string.Equals(r, "SuperAdmin", StringComparison.OrdinalIgnoreCase)))
        {
            return await db.Permissions.AsNoTracking().Select(p => p.Module + "." + p.Action).ToListAsync(ct);
        }

        var roleIds = await db.UserRoles.Where(ur => ur.UserId == userId).Select(ur => ur.RoleId).ToListAsync(ct);

        var rolePermissionIds = await db.RolePermissions
            .Where(rp => roleIds.Contains(rp.RoleId))
            .Select(rp => rp.PermissionId)
            .ToListAsync(ct);

        var overrides = await db.UserPermissions
            .IgnoreQueryFilters()
            .Where(up => up.UserId == userId)
            .ToListAsync(ct);

        var denied = overrides.Where(o => !o.IsGranted).Select(o => o.PermissionId).ToHashSet();
        var granted = overrides.Where(o => o.IsGranted).Select(o => o.PermissionId).ToHashSet();

        var allowedIds = rolePermissionIds.ToHashSet();
        allowedIds.UnionWith(granted);
        allowedIds.ExceptWith(denied); // explicit deny always wins

        if (allowedIds.Count == 0) return [];

        return await db.Permissions
            .AsNoTracking()
            .Where(p => allowedIds.Contains(p.Id))
            .Select(p => p.Module + "." + p.Action)
            .ToListAsync(ct);
    }
}

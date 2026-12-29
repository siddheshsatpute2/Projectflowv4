using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

/// <summary>Tenant settings: numbering prefixes, default currency, fiscal year start, payment terms.</summary>
[ApiController]
[Route("api/settings")]
public class SettingsController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit) : ControllerBase
{
    [HttpGet]
    [HasPermission("Settings.View")]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        if (tenant.TenantId is null) return Unauthorized();
        var stored = await db.SystemSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);

        return Ok(SettingsService.Defaults.Select(d => new
        {
            key = d.Key,
            label = d.Label,
            value = stored.TryGetValue(d.Key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : d.Fallback,
            isDefault = !stored.ContainsKey(d.Key)
        }));
    }

    [HttpPut]
    [HasPermission("Settings.Edit")]
    public async Task<IActionResult> Update(Dictionary<string, string> values, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();

        var allowed = SettingsService.Defaults.Select(d => d.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existing = await db.SystemSettings.ToListAsync(ct);

        foreach (var (key, raw) in values)
        {
            if (!allowed.Contains(key)) continue;
            var value = (raw ?? "").Trim();
            var row = existing.FirstOrDefault(s => s.Key == key);
            if (row is null)
            {
                db.SystemSettings.Add(new SystemSetting
                {
                    Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, Key = key, Value = value,
                    UpdatedBy = tenant.UserId, UpdatedAtUtc = DateTime.UtcNow
                });
            }
            else
            {
                row.Value = value;
                row.UpdatedBy = tenant.UserId;
                row.UpdatedAtUtc = DateTime.UtcNow;
            }
        }

        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("UPDATE", "SystemSetting", tenant.TenantId.Value.ToString(), null,
            new { keys = values.Keys.ToArray() }, ct);

        return Ok(new { saved = values.Count });
    }
}

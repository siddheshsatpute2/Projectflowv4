using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/audit-logs")]
public class AuditLogsController(ProjectFlowDbContext db, ITenantContext tenant) : ControllerBase
{
    [HttpGet]
    [HasPermission("Audit.View")]
    public async Task<IActionResult> List([FromQuery] string? entityName, [FromQuery] string? action,
        [FromQuery] Guid? userId, [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = tenant.IsSuperAdmin ? db.AuditLogs.IgnoreQueryFilters().AsNoTracking() : db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(entityName)) query = query.Where(a => a.EntityName == entityName);
        if (!string.IsNullOrWhiteSpace(action)) query = query.Where(a => a.ActionType == action);
        if (userId is not null) query = query.Where(a => a.UserId == userId);
        if (from is not null) query = query.Where(a => a.TimestampUtc >= from);
        if (to is not null) query = query.Where(a => a.TimestampUtc <= to);

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(a => a.TimestampUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return Ok(new { items, total, page, pageSize });
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;

namespace ProjectFlow.Api.Controllers;

/// <summary>Login and Session Management (Super Admin): sign-in history and active sessions.</summary>
[ApiController]
[Route("api/sessions")]
[SuperAdminOnly]
public class SessionsController(ProjectFlowDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool activeOnly = true, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var query = db.RefreshTokens.IgnoreQueryFilters().AsNoTracking();
        if (activeOnly) query = query.Where(t => t.RevokedAtUtc == null && t.ExpiresAtUtc > now);

        var tokens = await query.OrderByDescending(t => t.CreatedAtUtc).Take(200).ToListAsync(ct);
        var userIds = tokens.Select(t => t.UserId).Distinct().ToList();

        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.UserName, u.FullName }).ToListAsync(ct);

        return Ok(tokens.Select(t => new
        {
            t.Id,
            t.UserId,
            username = users.FirstOrDefault(u => u.Id == t.UserId)?.UserName,
            fullName = users.FirstOrDefault(u => u.Id == t.UserId)?.FullName,
            t.CreatedAtUtc,
            t.ExpiresAtUtc,
            t.RevokedAtUtc,
            t.RevokedReason,
            t.IpAddress,
            t.UserAgent,
            isActive = t.RevokedAtUtc == null && t.ExpiresAtUtc > now
        }));
    }

    [HttpPost("{id:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken ct)
    {
        var token = await db.RefreshTokens.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Id == id, ct);
        if (token is null) return NotFound();
        if (token.RevokedAtUtc is not null) return Ok(new { token.Id, token.RevokedAtUtc });

        token.RevokedAtUtc = DateTime.UtcNow;
        token.RevokedReason = "Revoked by administrator";
        await db.SaveChangesAsync(ct);
        return Ok(new { token.Id, token.RevokedAtUtc });
    }

    [HttpGet("login-history")]
    public async Task<IActionResult> LoginHistory([FromQuery] int take = 100, CancellationToken ct = default)
    {
        take = Math.Clamp(take, 1, 500);
        var rows = await db.LoginHistories.AsNoTracking()
            .OrderByDescending(l => l.TimestampUtc).Take(take).ToListAsync(ct);
        return Ok(rows);
    }
}

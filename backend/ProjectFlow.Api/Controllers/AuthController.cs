using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Services;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(
    ProjectFlowDbContext db,
    UserManager<ApplicationUser> userManager,
    TokenService tokenService,
    ITenantContext tenant,
    IPermissionService permissionService,
    IConfiguration config,
    IHttpContextAccessor accessor) : ControllerBase
{
    public record LoginInput(string Email, string Password);
    public record RefreshInput(string RefreshToken);
    public record LogoutInput(string? RefreshToken);

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(LoginInput input, CancellationToken ct)
    {
        var email = (input.Email ?? string.Empty).Trim();
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var userAgent = Request.Headers.UserAgent.ToString();

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            await RecordLoginAsync(null, email, false, "Unknown user", ip, userAgent, ct);
            return Unauthorized(new { message = "Invalid email or password." });
        }

        if (user.IsDeleted || !user.IsActive)
        {
            await RecordLoginAsync(user, email, false, "Account deactivated", ip, userAgent, ct);
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "This account has been deactivated." });
        }

        if (user.TenantId is not null)
        {
            var company = await db.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == user.TenantId, ct);
            if (company is null || !company.IsActive || company.IsSuspended)
            {
                await RecordLoginAsync(user, email, false, "Company suspended or inactive", ip, userAgent, ct);
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "Your company account is suspended. Contact the platform administrator." });
            }
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            await RecordLoginAsync(user, email, false, "Account locked", ip, userAgent, ct);
            return StatusCode(StatusCodes.Status423Locked, new { message = "Account temporarily locked after repeated failed sign-in attempts." });
        }

        if (!await userManager.CheckPasswordAsync(user, input.Password ?? string.Empty))
        {
            await userManager.AccessFailedAsync(user);
            await RecordLoginAsync(user, email, false, "Wrong password", ip, userAgent, ct);
            return Unauthorized(new { message = "Invalid email or password." });
        }

        await userManager.ResetAccessFailedCountAsync(user);
        user.LastLoginAtUtc = DateTime.UtcNow;
        await userManager.UpdateAsync(user);

        var roles = await userManager.GetRolesAsync(user);
        var accessToken = tokenService.CreateAccessToken(user, roles);
        var refreshToken = await IssueRefreshTokenAsync(user, ip, userAgent, ct);

        await RecordLoginAsync(user, email, true, null, ip, userAgent, ct);
        await WriteAuditAsync("LOGIN", user, ct);

        return Ok(new
        {
            accessToken,
            expiresAtUtc = DateTime.UtcNow.AddMinutes(tokenService.AccessTokenMinutes),
            refreshToken,
            user = await BuildProfileAsync(user, roles, ct)
        });
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Refresh(RefreshInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.RefreshToken)) return Unauthorized(new { message = "Refresh token is required." });

        var hash = TokenService.Hash(input.RefreshToken);
        var stored = await db.RefreshTokens.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (stored is null) return Unauthorized(new { message = "Invalid refresh token." });

        if (stored.RevokedAtUtc is not null)
        {
            // Re-use of an already rotated token: assume theft and revoke the whole family.
            await RevokeAllAsync(stored.UserId, "Refresh token reuse detected", ct);
            return Unauthorized(new { message = "Refresh token is no longer valid." });
        }

        if (stored.ExpiresAtUtc <= DateTime.UtcNow) return Unauthorized(new { message = "Refresh token has expired." });

        var user = await userManager.FindByIdAsync(stored.UserId.ToString());
        if (user is null || user.IsDeleted || !user.IsActive) return Unauthorized(new { message = "User is no longer active." });

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var userAgent = Request.Headers.UserAgent.ToString();

        var newRefresh = TokenService.NewRefreshToken();
        stored.RevokedAtUtc = DateTime.UtcNow;
        stored.RevokedReason = "Rotated";
        stored.ReplacedByTokenHash = TokenService.Hash(newRefresh);
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TenantId = user.TenantId,
            TokenHash = stored.ReplacedByTokenHash,
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(tokenService.RefreshTokenDays),
            IpAddress = ip,
            UserAgent = userAgent
        });
        await db.SaveChangesAsync(ct);

        var roles = await userManager.GetRolesAsync(user);
        return Ok(new
        {
            accessToken = tokenService.CreateAccessToken(user, roles),
            expiresAtUtc = DateTime.UtcNow.AddMinutes(tokenService.AccessTokenMinutes),
            refreshToken = newRefresh,
            user = await BuildProfileAsync(user, roles, ct)
        });
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(LogoutInput input, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(input.RefreshToken))
        {
            var hash = TokenService.Hash(input.RefreshToken);
            var stored = await db.RefreshTokens.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
            if (stored is not null && stored.RevokedAtUtc is null)
            {
                stored.RevokedAtUtc = DateTime.UtcNow;
                stored.RevokedReason = "Logout";
                await db.SaveChangesAsync(ct);
            }
        }

        if (tenant.UserId is not null)
        {
            db.AuditLogs.Add(new AuditLog
            {
                TenantId = tenant.TenantId,
                BranchId = tenant.BranchId,
                UserId = tenant.UserId,
                Username = tenant.UserName,
                ActionType = "LOGOUT",
                EntityName = "User",
                EntityId = tenant.UserId.Value.ToString(),
                TimestampUtc = DateTime.UtcNow,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                Source = "Application",
                Result = "Success",
                CorrelationId = tenant.CorrelationId
            });
            await db.SaveChangesAsync(ct);
        }

        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        if (tenant.UserId is null) return Unauthorized();
        var user = await userManager.FindByIdAsync(tenant.UserId.Value.ToString());
        if (user is null) return Unauthorized();
        var roles = await userManager.GetRolesAsync(user);
        return Ok(await BuildProfileAsync(user, roles, ct));
    }

    // ---------------------------------------------------------------------------------------

    private async Task<object> BuildProfileAsync(ApplicationUser user, IList<string> roles, CancellationToken ct)
    {
        var permissions = await permissionService.GetPermissionsAsync(user.Id, ct);
        var company = user.TenantId is null
            ? null
            : await db.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == user.TenantId, ct);

        return new
        {
            id = user.Id,
            email = user.Email,
            fullName = user.FullName,
            tenantId = user.TenantId,
            tenantName = company?.Name,
            branchId = user.BranchId,
            departmentId = user.DepartmentId,
            roles,
            permissions
        };
    }

    private async Task<string> IssueRefreshTokenAsync(ApplicationUser user, string? ip, string? userAgent, CancellationToken ct)
    {
        var token = TokenService.NewRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TenantId = user.TenantId,
            TokenHash = TokenService.Hash(token),
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(tokenService.RefreshTokenDays),
            IpAddress = ip,
            UserAgent = userAgent
        });
        await db.SaveChangesAsync(ct);
        return token;
    }

    private async Task RevokeAllAsync(Guid userId, string reason, CancellationToken ct)
    {
        var tokens = await db.RefreshTokens.IgnoreQueryFilters()
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null)
            .ToListAsync(ct);
        foreach (var token in tokens)
        {
            token.RevokedAtUtc = DateTime.UtcNow;
            token.RevokedReason = reason;
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task RecordLoginAsync(ApplicationUser? user, string email, bool success, string? failureReason, string? ip, string? userAgent, CancellationToken ct)
    {
        db.LoginHistories.Add(new LoginHistory
        {
            UserId = user?.Id,
            TenantId = user?.TenantId,
            Username = email,
            Success = success,
            FailureReason = failureReason,
            IpAddress = ip,
            UserAgent = userAgent,
            TimestampUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }

    private async Task WriteAuditAsync(string action, ApplicationUser user, CancellationToken ct)
    {
        db.AuditLogs.Add(new AuditLog
        {
            TenantId = user.TenantId,
            UserId = user.Id,
            Username = user.Email,
            ActionType = action,
            EntityName = "User",
            EntityId = user.Id.ToString(),
            TimestampUtc = DateTime.UtcNow,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            DeviceInformation = Request.Headers.UserAgent.ToString(),
            Source = "Application",
            Result = "Success",
            CorrelationId = tenant.CorrelationId
        });
        await db.SaveChangesAsync(ct);
    }
}

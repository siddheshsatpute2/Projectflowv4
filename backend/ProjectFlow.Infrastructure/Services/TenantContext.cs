using System.Security.Claims;

namespace ProjectFlow.Infrastructure.Services;

public interface ITenantContext
{
    Guid? TenantId { get; }
    Guid? BranchId { get; }
    Guid? UserId { get; }
    string? UserName { get; }
    bool IsSuperAdmin { get; }
    bool IsAuthenticated { get; }
    string CorrelationId { get; }
}

public sealed class HttpTenantContext : ITenantContext
{
    private readonly IHttpContextAccessor _accessor;
    private string? _correlationId;

    public HttpTenantContext(IHttpContextAccessor accessor) => _accessor = accessor;

    private ClaimsPrincipal? User => _accessor.HttpContext?.User;

    public Guid? TenantId => Guid.TryParse(User?.FindFirst(JwtClaims.TenantId)?.Value, out var id) ? id : null;
    public Guid? BranchId => Guid.TryParse(User?.FindFirst(JwtClaims.BranchId)?.Value, out var id) ? id : null;
    public Guid? UserId => Guid.TryParse(User?.FindFirst(JwtClaims.UserId)?.Value, out var id) ? id : null;
    public string? UserName => User?.FindFirst(JwtClaims.UserName)?.Value ?? User?.FindFirst(JwtClaims.Email)?.Value;
    public bool IsSuperAdmin => User?.IsInRole("SuperAdmin") ?? false;
    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;
    public string CorrelationId => _correlationId ??= _accessor.HttpContext?.TraceIdentifier ?? Guid.NewGuid().ToString("N");
}

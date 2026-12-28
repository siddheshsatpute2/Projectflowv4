namespace ProjectFlow.Infrastructure.Models;

/// <summary>Global permission catalogue entry, e.g. Module="Customers", Action="Create".</summary>
public class Permission
{
    public int Id { get; set; }
    public string Module { get; set; } = "";
    public string Action { get; set; } = "";
    public string? Description { get; set; }
    /// <summary>"Module.Action", e.g. "Customers.Create".</summary>
    public string Name => $"{Module}.{Action}";
}

public class RolePermission
{
    public Guid RoleId { get; set; }
    public int PermissionId { get; set; }
}

/// <summary>Per-user override. IsGranted=false is an explicit deny and wins over any role grant.</summary>
public class UserPermission
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public int PermissionId { get; set; }
    public bool IsGranted { get; set; }
}

public class RefreshToken
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid? TenantId { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? RevokedReason { get; set; }
    public string? ReplacedByTokenHash { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
}

public class LoginHistory
{
    public long Id { get; set; }
    public Guid? UserId { get; set; }
    public Guid? TenantId { get; set; }
    public string Username { get; set; } = "";
    public bool Success { get; set; }
    public string? FailureReason { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime TimestampUtc { get; set; }

    /// <summary>Identifies the session (the refresh-token row) this login created.</summary>
    public Guid? SessionId { get; set; }
    public DateTime? LogoutAtUtc { get; set; }
}

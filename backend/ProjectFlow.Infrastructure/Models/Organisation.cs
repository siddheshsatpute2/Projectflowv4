using Microsoft.AspNetCore.Identity;

namespace ProjectFlow.Infrastructure.Models;

/// <summary>A tenant. Every tenant-owned record carries this Company's Id as TenantId.</summary>
public class Company
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? Country { get; set; }
    public string? Gstin { get; set; }
    public string SubscriptionPlan { get; set; } = "Standard";

    /// <summary>Maximum number of users allowed in this company (null = unlimited).</summary>
    public int? SeatLimit { get; set; }

    /// <summary>When set, the company can no longer sign in after this moment.</summary>
    public DateTime? SubscriptionExpiresAtUtc { get; set; }

    /// <summary>Comma-separated module names the plan covers (null = all modules).</summary>
    public string? EnabledModules { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsSuspended { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? SuspendedAtUtc { get; set; }
    public string? SuspensionReason { get; set; }
}

public class Branch
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? CreatedBy { get; set; }
}

public class Department
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = "";
    public Guid? TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? DepartmentId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
    public bool IsDeleted { get; set; }

    // TOTP-based multi-factor authentication (authenticator app).
    public string? MfaSecret { get; set; }
    public bool MfaEnabled { get; set; }
    public DateTime? MfaEnabledAtUtc { get; set; }
}

public class ApplicationRole : IdentityRole<Guid>
{
    /// <summary>null for the four system roles that exist for every tenant.</summary>
    public Guid? TenantId { get; set; }
    public string? Description { get; set; }
    public bool IsSystem { get; set; }
}

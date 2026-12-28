namespace ProjectFlow.Infrastructure.Services;

/// <summary>Claim types used in the access token. Short names, no inbound claim mapping.</summary>
public static class JwtClaims
{
    public const string UserId = "sub";
    public const string TenantId = "tenant_id";
    public const string BranchId = "branch_id";
    public const string DepartmentId = "department_id";
    public const string UserName = "name";
    public const string Email = "email";
    public const string FullName = "full_name";
    public const string Role = "role";
}

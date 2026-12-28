namespace ProjectFlow.Infrastructure.Models;

public class AuditLog
{
    public long Id { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? UserId { get; set; }
    public string? Username { get; set; }
    public string ActionType { get; set; } = "";
    public string EntityName { get; set; } = "";
    public string? EntityId { get; set; }
    public string? OldValuesJson { get; set; }
    public string? NewValuesJson { get; set; }
    public DateTime TimestampUtc { get; set; }
    public string? IpAddress { get; set; }
    public string? DeviceInformation { get; set; }
    public string? Result { get; set; } = "Success";
    public string Source { get; set; } = "Application";
    public string? CorrelationId { get; set; }
}

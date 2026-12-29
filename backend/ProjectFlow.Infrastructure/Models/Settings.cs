namespace ProjectFlow.Infrastructure.Models;

/// <summary>One tenant-level setting (key → value), e.g. numbering prefixes, currency, fiscal year start.</summary>
public class SystemSetting
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public Guid? UpdatedBy { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

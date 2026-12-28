using Microsoft.AspNetCore.Http;
using System.Text.Json;
using ProjectFlow.Infrastructure.Models;

namespace ProjectFlow.Infrastructure.Services;

public interface IAuditWriter
{
    Task WriteAsync(string action, string entity, string? entityId, string? oldJson, string? newJson, CancellationToken ct = default);
    Task WriteAsync(string action, string entity, string? entityId, object? oldValues, object? newValues, CancellationToken ct = default);
}

/// <summary>
/// Adds an AuditLogs row to the current DbContext. The caller saves it in the same
/// database transaction as the business change, so the two commit or roll back together.
/// </summary>
public sealed class AuditWriter(ProjectFlowDbContext db, ITenantContext tenant, IHttpContextAccessor accessor) : IAuditWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public Task WriteAsync(string action, string entity, string? entityId, string? oldJson, string? newJson, CancellationToken ct = default)
    {
        var ctx = accessor.HttpContext;
        db.AuditLogs.Add(new AuditLog
        {
            TenantId = tenant.TenantId,
            BranchId = tenant.BranchId,
            UserId = tenant.UserId,
            Username = tenant.UserName,
            ActionType = action,
            EntityName = entity,
            EntityId = entityId,
            OldValuesJson = oldJson,
            NewValuesJson = newJson,
            TimestampUtc = DateTime.UtcNow,
            IpAddress = ctx?.Connection.RemoteIpAddress?.ToString(),
            DeviceInformation = ctx?.Request.Headers.UserAgent.ToString(),
            Source = "Application",
            Result = "Success",
            CorrelationId = tenant.CorrelationId
        });
        return Task.CompletedTask;
    }

    public Task WriteAsync(string action, string entity, string? entityId, object? oldValues, object? newValues, CancellationToken ct = default)
        => WriteAsync(action, entity, entityId,
            oldValues is null ? null : JsonSerializer.Serialize(oldValues, JsonOptions),
            newValues is null ? null : JsonSerializer.Serialize(newValues, JsonOptions), ct);
}

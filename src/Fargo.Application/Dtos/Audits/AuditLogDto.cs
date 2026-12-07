using Fargo.Core.Audits;

namespace Fargo.Application.Dtos.Audits;

/// <param name="IpAddress">
/// <see langword="null"/> when the origin was unknown or the command did not come from a network request.
/// </param>
/// <param name="IsLlmRequest">
/// Whether the caller declared that an LLM agent made the request. A hint, not proof.
/// </param>
public sealed record AuditLogDto(
    Guid Guid,
    Guid ActorGuid,
    AuditLogType AuditLogType,
    AuditSourceType SourceType,
    string? IpAddress,
    bool IsLlmRequest,
    DateTimeOffset OccurredAt,
    IReadOnlyDictionary<string, AuditValue> Metadata
);

public static class AuditLogDtoMappings
{
    public static AuditLogDto ToDto(this AuditLog auditLog)
    {
        return new AuditLogDto(
            auditLog.Guid,
            auditLog.ActorGuid,
            auditLog.AuditLogType,
            auditLog.SourceType,
            auditLog.IpAddress?.ToString(),
            auditLog.IsLlmRequest,
            auditLog.OccurredAt,
            auditLog.Metadata.Values
        );
    }
}

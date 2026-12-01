using Fargo.Core.Entities.Actors;
using System.Net;

namespace Fargo.Core.Audits;

/// <summary>
/// An immutable record of a command an actor executed, with a snapshot of the command's data.
/// </summary>
/// <remarks>
/// Audit logs are removed when the acting actor is deleted. Read access is actor-scoped: only an
/// actor with access to the acting actor can read its audit logs. Audit logs are not associated
/// with partitions. The type of the actor is not stored: read it from the actor.
/// </remarks>
public class AuditLog
{
    public Guid Guid { get; private set; } = Guid.NewGuid();

    public Guid ActorGuid { get; private init; }

    public AuditLogType AuditLogType { get; private init; }

    public DateTimeOffset OccurredAt { get; private init; }

    public AuditMetadata Metadata { get; private init; } = new();

    /// <summary>
    /// How the command reached the server.
    /// </summary>
    public AuditSourceType SourceType { get; private init; }

    /// <summary>
    /// The address the request came from. <see langword="null"/> when it is unknown or the command did not come
    /// from a network request.
    /// </summary>
    public IPAddress? IpAddress { get; private init; }

    /// <summary>
    /// Whether the caller said the request was made by an LLM agent. The caller declares it, so treat it as a
    /// hint rather than proof.
    /// </summary>
    public bool IsLlmRequest { get; private init; }

    // Required by EF Core.
    private AuditLog() { }

    private AuditLog(
        Guid actorGuid,
        AuditLogType auditLogType,
        AuditMetadata metadata,
        DateTimeOffset occurredAt,
        AuditSourceType sourceType,
        IPAddress? ipAddress,
        bool isLlmRequest)
    {
        ActorGuid = actorGuid;
        AuditLogType = auditLogType;
        Metadata = metadata;
        OccurredAt = occurredAt;
        SourceType = sourceType;
        IpAddress = ipAddress;
        IsLlmRequest = isLlmRequest;
    }

    public static AuditLog ForCommand(
        Guid actorGuid,
        AuditLogType auditLogType,
        AuditMetadata metadata,
        DateTimeOffset occurredAt,
        AuditSourceType sourceType = AuditSourceType.Http,
        IPAddress? ipAddress = null,
        bool isLlmRequest = false)
    {
        ArgumentNullException.ThrowIfNull(metadata);

        return new AuditLog(actorGuid, auditLogType, metadata, occurredAt, sourceType, ipAddress, isLlmRequest);
    }
}
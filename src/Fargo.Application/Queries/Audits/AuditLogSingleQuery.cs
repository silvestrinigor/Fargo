using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Audits;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.Audits;

public sealed record AuditLogSingleQuery(Guid AuditLogGuid) : IQuery<AuditLogDto?>;

/// <remarks>
/// Requires <see cref="ActionType.ReadAuditLogs"/>. Null when the audit log does not exist or belongs to an actor the caller cannot access.
/// </remarks>
public sealed class AuditLogSingleQueryHandler(
    IActorRepository actorRepository,
    IAuditLogQueryRepository auditLogQueryRepository,
    ICurrentActor currentActor
) : IQueryHandler<AuditLogSingleQuery, AuditLogDto?>
{
    public async Task<AuditLogDto?> HandleAsync(AuditLogSingleQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadAuditLogs);

        var auditLog = await auditLogQueryRepository.GetInfoByGuidAsync(
            query.AuditLogGuid,
            actor.ToAuditLogAccessScope(),
            cancellationToken);

        return auditLog;
    }
}

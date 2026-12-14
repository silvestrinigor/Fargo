using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Audits;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Audits;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.Audits;

public sealed record AuditLogsQuery(
    Pagination WithPagination,
    Guid? ActorGuid = null,
    ActorType? ActorType = null,
    AuditLogType? AuditLogType = null,
    AuditSourceType? SourceType = null,
    DateTimeOffset? PeriodStart = null,
    DateTimeOffset? PeriodEnd = null,
    Sort? Sort = null
) : IQuery<PagedResult<AuditLogDto>>;

/// <remarks>
/// Requires <see cref="ActionType.ReadAuditLogs"/>, and only returns audit logs of actors the caller can access.
/// </remarks>
public sealed class AuditLogsQueryHandler(
    IActorRepository actorRepository,
    IAuditLogQueryRepository auditLogQueryRepository,
    ICurrentActor currentActor
) : IQueryHandler<AuditLogsQuery, PagedResult<AuditLogDto>>
{
    public async Task<PagedResult<AuditLogDto>> HandleAsync(AuditLogsQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadAuditLogs);

        var accessScope = actor.ToAuditLogAccessScope();

        var result = await auditLogQueryRepository.GetManyInfoAsync(
            query.WithPagination,
            accessScope,
            query.ActorGuid,
            query.ActorType,
            query.AuditLogType,
            query.SourceType,
            query.PeriodStart,
            query.PeriodEnd,
            query.Sort,
            cancellationToken
        );

        return result;
    }
}

internal static class AuditLogAccessScopeExtensions
{
    public static AuditLogAccessScope ToAuditLogAccessScope(this ResolvedActor actor)
        => new(
            actor.Guid,
            [.. actor.PartitionAccessGuids],
            actor.HasPartitionAccess(FargoCoreWellKnowGuids.GlobalPartitionGuid));
}

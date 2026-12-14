using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.ServiceAccounts;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Events;

namespace Fargo.Application.Queries.ServiceAccounts;

public sealed record ServiceAccountEventsQuery(
    Pagination WithPagination,
    Guid? ServiceAccountGuid = null,
    ServiceAccountEventType? EventType = null,
    Guid? ActorGuid = null,
    DateTimeOffset? PeriodStart = null,
    DateTimeOffset? PeriodEnd = null,
    Sort? Sort = null
) : IQuery<PagedResult<ServiceAccountEventDto>>;

/// <remarks>
/// Requires <see cref="ActionType.ReadServiceAccountEvents"/>, and only returns events of service accounts accessible
/// through one of the actor's partitions.
/// </remarks>
public sealed class ServiceAccountEventsQueryHandler(
    IActorRepository actorRepository,
    IServiceAccountEventQueryRepository serviceAccountEventQueryRepository,
    ICurrentActor currentActor
) : IQueryHandler<ServiceAccountEventsQuery, PagedResult<ServiceAccountEventDto>>
{
    public async Task<PagedResult<ServiceAccountEventDto>> HandleAsync(
        ServiceAccountEventsQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadServiceAccountEvents);

        return await serviceAccountEventQueryRepository.GetManyInfoAsync(
            query.WithPagination,
            actor.PartitionAccessGuids,
            query.ServiceAccountGuid,
            query.EventType,
            query.ActorGuid,
            query.PeriodStart,
            query.PeriodEnd,
            query.Sort,
            cancellationToken);
    }
}

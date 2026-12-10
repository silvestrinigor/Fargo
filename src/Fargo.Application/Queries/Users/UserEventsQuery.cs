using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Users;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Events;

namespace Fargo.Application.Queries.Users;

public sealed record UserEventsQuery(
    Pagination WithPagination,
    Guid? UserGuid = null,
    UserEventType? EventType = null,
    Guid? ActorGuid = null,
    DateTimeOffset? PeriodStart = null,
    DateTimeOffset? PeriodEnd = null,
    Sort? Sort = null
) : IQuery<PagedResult<UserEventDto>>;

/// <remarks>
/// Requires <see cref="ActionType.ReadUserEvents"/>, and only returns events of users accessible
/// through one of the actor's partitions.
/// </remarks>
public sealed class UserEventsQueryHandler(
    IActorRepository actorRepository,
    IUserEventQueryRepository userEventQueryRepository,
    ICurrentActor currentActor
) : IQueryHandler<UserEventsQuery, PagedResult<UserEventDto>>
{
    public async Task<PagedResult<UserEventDto>> HandleAsync(
        UserEventsQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadUserEvents);

        return await userEventQueryRepository.GetManyInfoAsync(
            query.WithPagination,
            actor.PartitionAccessGuids,
            query.UserGuid,
            query.EventType,
            query.ActorGuid,
            query.PeriodStart,
            query.PeriodEnd,
            query.Sort,
            cancellationToken);
    }
}

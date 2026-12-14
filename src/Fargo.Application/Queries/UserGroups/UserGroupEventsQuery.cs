using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.UserGroups;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Events;

namespace Fargo.Application.Queries.UserGroups;

public sealed record UserGroupEventsQuery(
    Pagination WithPagination,
    Guid? UserGroupGuid = null,
    UserGroupEventType? EventType = null,
    Guid? ActorGuid = null,
    DateTimeOffset? PeriodStart = null,
    DateTimeOffset? PeriodEnd = null,
    Sort? Sort = null
) : IQuery<PagedResult<UserGroupEventDto>>;

/// <remarks>
/// Requires <see cref="ActionType.ReadUserGroupEvents"/>, and only returns events of user groups accessible
/// through one of the actor's partitions.
/// </remarks>
public sealed class UserGroupEventsQueryHandler(
    IActorRepository actorRepository,
    IUserGroupEventQueryRepository userGroupEventQueryRepository,
    ICurrentActor currentActor
) : IQueryHandler<UserGroupEventsQuery, PagedResult<UserGroupEventDto>>
{
    public async Task<PagedResult<UserGroupEventDto>> HandleAsync(
        UserGroupEventsQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadUserGroupEvents);

        return await userGroupEventQueryRepository.GetManyInfoAsync(
            query.WithPagination,
            actor.PartitionAccessGuids,
            query.UserGroupGuid,
            query.EventType,
            query.ActorGuid,
            query.PeriodStart,
            query.PeriodEnd,
            query.Sort,
            cancellationToken);
    }
}

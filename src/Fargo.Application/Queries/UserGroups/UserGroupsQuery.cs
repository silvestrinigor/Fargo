using Fargo.Application.Abstractions;
using Fargo.Application.Common;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.UserGroups;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.UserGroups;

public sealed record UserGroupsQuery(
    Pagination WithPagination,
    IReadOnlyCollection<Guid>? ChildOfAnyOfThesePartitions = null,
    Sort? Sort = null,
    string? Search = null,
    IReadOnlyCollection<Guid>? Guids = null,
    Guid? ParentUserGroupGuid = null,
    bool? RootsOnly = null,
    bool? WithoutVisibleParentGroup = null
) : IQuery<PagedResult<UserGroupSummaryDto>>;

public sealed class UserGroupsQueryHandler(
    IActorRepository actorRepository,
    IUserGroupQueryRepository userGroupRepository,
    ICurrentActor currentActor
) : IQueryHandler<UserGroupsQuery, PagedResult<UserGroupSummaryDto>>
{
    public async Task<PagedResult<UserGroupSummaryDto>> HandleAsync(
        UserGroupsQuery query,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.GetResolvedActorAsync(currentActor.Guid, currentActor.ActorType, cancellationToken);

        ActorNotFoundFargoApplicationException.ThrowIfNull(actor, currentActor.Guid, currentActor.ActorType);

        actor.ThrowIfPermissionDenied(ActionType.ReadUserGroup);

        var partitionGuids =
            PartitionQueryFilter.ForPartitionedEntities(
                actor.PartitionAccessGuids,
                query.ChildOfAnyOfThesePartitions);

        var userGroups = await userGroupRepository.GetManyInfoAsync(
            query.WithPagination,
            partitionGuids,
            query.Sort,
            query.Search,
            query.Guids,
            query.ParentUserGroupGuid,
            query.RootsOnly,
            query.WithoutVisibleParentGroup,
            cancellationToken);

        return userGroups;
    }
}

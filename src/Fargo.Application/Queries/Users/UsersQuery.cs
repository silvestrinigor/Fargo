using Fargo.Application.Abstractions;
using Fargo.Application.Common;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Users;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.Users;

public sealed record UsersQuery(
    Pagination WithPagination,
    IReadOnlyCollection<Guid>? ChildOfAnyOfThesePartitions = null,
    Sort? Sort = null,
    string? Search = null,
    IReadOnlyCollection<Guid>? Guids = null,
    IReadOnlyCollection<Guid>? UserGroupGuids = null,
    bool? Ungrouped = null,
    bool? WithoutVisibleGroup = null
) : IQuery<PagedResult<UserSummaryDto>>;

public sealed class UsersQueryHandler(
    IActorRepository actorRepository,
    IUserQueryRepository userRepository,
    ICurrentActor currentActor
) : IQueryHandler<UsersQuery, PagedResult<UserSummaryDto>>
{
    public async Task<PagedResult<UserSummaryDto>> HandleAsync(
        UsersQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.GetResolvedActorAsync(currentActor.Guid, currentActor.ActorType, cancellationToken);

        ActorNotFoundFargoApplicationException.ThrowIfNull(actor, currentActor.Guid, currentActor.ActorType);

        actor.ThrowIfPermissionDenied(ActionType.ReadUser);

        var partitionGuids =
            PartitionQueryFilter.ForPartitionedEntities(
                actor.PartitionAccessGuids,
                query.ChildOfAnyOfThesePartitions);

        var users = await userRepository.GetManyInfoAsync(
            query.WithPagination,
            partitionGuids,
            query.Sort,
            query.Search,
            query.Guids,
            query.UserGroupGuids,
            query.Ungrouped,
            query.WithoutVisibleGroup,
            cancellationToken);

        return users;
    }
}

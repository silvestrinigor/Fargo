using Fargo.Application.Abstractions;
using Fargo.Application.Common;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Partitions;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.Partitions;

/// <summary>
/// The entities of every kind placed directly in the given partitions.
/// </summary>
/// <param name="PartitionGuids">
/// The partitions to list from. Null or empty lists every partition the actor can access. A requested partition the
/// actor cannot access is left out, so a request for partitions the actor can see none of returns an empty page.
/// </param>
/// <param name="Types">The kinds to list. Null or empty lists every kind the actor may read. <see cref="EntityType.Partition"/> is never listed.</param>
/// <param name="Sort"><c>name</c> or <c>type</c>, optionally with a leading <c>-</c>.</param>
/// <param name="Search">Case-insensitive text, matched the way each kind's own list matches it.</param>
public sealed record PartitionEntitiesQuery(
    Pagination WithPagination,
    IReadOnlyCollection<Guid>? PartitionGuids = null,
    IReadOnlyCollection<EntityType>? Types = null,
    Sort? Sort = null,
    string? Search = null
) : IQuery<PagedResult<PartitionEntityDto>>;

public sealed class PartitionEntitiesQueryHandler(
    IActorRepository actorRepository,
    IPartitionEntityQueryRepository partitionEntityRepository,
    ICurrentActor currentActor
) : IQueryHandler<PartitionEntitiesQuery, PagedResult<PartitionEntityDto>>
{
    public async Task<PagedResult<PartitionEntityDto>> HandleAsync(
        PartitionEntitiesQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadPartition);

        // The actor's partitions, intersected with the requested ones; empty or null lists all of the actor's.
        var partitionGuids = PartitionQueryFilter.ForPartitionedEntities(
            actor.PartitionAccessGuids, query.PartitionGuids) ?? [];
        // A kind the actor cannot read is left out rather than failing the request, so a restricted actor still sees
        // the kinds it may. Users and service accounts are both actors, read with a permission each.
        var actorTypes = new HashSet<ActorType>();

        if (actor.HasPermission(ActionType.ReadUser))
        {
            actorTypes.Add(ActorType.User);
        }

        if (actor.HasPermission(ActionType.ReadServiceAccount))
        {
            actorTypes.Add(ActorType.Service);
        }

        var readable = new HashSet<EntityType>();

        if (actor.HasPermission(ActionType.ReadArticle))
        {
            readable.Add(EntityType.Article);
        }

        if (actor.HasPermission(ActionType.ReadItem))
        {
            readable.Add(EntityType.Item);
        }

        if (actor.HasPermission(ActionType.ReadUserGroup))
        {
            readable.Add(EntityType.UserGroup);
        }

        if (actor.HasPermission(ActionType.ReadSupplyOrders))
        {
            readable.Add(EntityType.SupplyOrder);
        }

        if (actorTypes.Count > 0)
        {
            readable.Add(EntityType.Actor);
        }

        if (query.Types is { Count: > 0 })
        {
            readable.IntersectWith(query.Types);
        }

        return await partitionEntityRepository.GetManyInfoAsync(
            partitionGuids,
            readable,
            actorTypes,
            query.WithPagination,
            query.Sort,
            query.Search,
            cancellationToken);
    }
}

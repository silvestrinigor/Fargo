using Fargo.Application.Abstractions;
using Fargo.Application.Common;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Items;

namespace Fargo.Application.Queries.Items;

/// <param name="ParentContainer">Only items placed directly inside this container. It wins over <paramref name="RootsOnly"/>.</param>
/// <param name="RootsOnly">When <see langword="true"/>, only items that are in no container.</param>
/// <param name="ArticleGuid">Only items of this article.</param>
/// <param name="Search">Matched against the item's own name (an item without a name never matches), or a full GUID.</param>
public sealed record ItemsQuery(
    Pagination WithPagination,
    IReadOnlyCollection<Guid>? ChildOfAnyOfThesePartitions = null,
    Sort? Sort = null,
    string? Search = null,
    ItemStatus? Status = null,
    DateTimeOffset? ExpiresBefore = null,
    IReadOnlyCollection<Guid>? Guids = null,
    Guid? ParentContainer = null,
    bool? RootsOnly = null,
    Guid? ArticleGuid = null
) : IQuery<PagedResult<ItemSummaryDto>>;

public sealed class ItemsQueryHandler(
    IActorRepository actorRepository,
    IItemQueryRepository itemRepository,
    ICurrentActor currentActor
) : IQueryHandler<ItemsQuery, PagedResult<ItemSummaryDto>>
{
    public async Task<PagedResult<ItemSummaryDto>> HandleAsync(
        ItemsQuery query,
        CancellationToken cancellationToken = default)
    {
        var pagination = query.WithPagination;

        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadItem);

        var partitionGuids =
            PartitionQueryFilter.ForPartitionedEntities(
                actor.PartitionAccessGuids,
                query.ChildOfAnyOfThesePartitions
            );

        var items = await itemRepository.GetManyInfoOrderedByGuidAsync(
            pagination,
            partitionGuids,
            query.Sort,
            query.Search,
            query.Status,
            query.ExpiresBefore,
            query.Guids,
            query.ParentContainer,
            query.RootsOnly,
            query.ArticleGuid,
            cancellationToken
        );

        return items;
    }
}

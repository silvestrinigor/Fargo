using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Items;

namespace Fargo.Application.Queries.Items;

/// <param name="IncludeDescendents">Also counts items in descendant containers.</param>
/// <param name="At">
/// UTC instant to evaluate the inventory at, rebuilt from the containment history.
/// <see langword="null"/> returns the current inventory.
/// </param>
public sealed record ItemContainerInventoryByGuidQuery(
    Guid ItemContainerGuid,
    IReadOnlyCollection<Guid>? ArticleGuids = null,
    bool IncludeDescendents = true,
    DateTimeOffset? At = null
) : IQuery<IReadOnlyCollection<ItemContainerInventoryDto>?>;

public sealed class ItemContainerInventoryQueryHandler(
    IActorRepository actorRepository,
    IItemQueryRepository itemQueryRepository,
    IItemRepository itemRepository,
    IItemStockHistoryRepository stockHistoryRepository,
    ICurrentActor currentActor
) : IQueryHandler<ItemContainerInventoryByGuidQuery, IReadOnlyCollection<ItemContainerInventoryDto>?>
{
    public async Task<IReadOnlyCollection<ItemContainerInventoryDto>?> HandleAsync(ItemContainerInventoryByGuidQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadItem);

        var itemExist = await itemQueryRepository.ExistByGuidAsync(query.ItemContainerGuid, actor.PartitionAccessGuids, cancellationToken);

        if (itemExist is false)
        {
            return null;
        }

        // The event-tracked stock before the latest horizon among the articles asked for is no longer known.
        if (query.At is { } instant
            && await stockHistoryRepository.GetLatestHorizonAsync(query.ArticleGuids, cancellationToken) is { } horizon
            && instant < horizon)
        {
            throw StockHistoryHorizon.Before(instant, horizon);
        }

        IReadOnlyCollection<ItemContainerInventoryDto>? inventory;

        if (query.At is { } at)
        {
            // Point-in-time inventory is resolved entirely from the containment
            // history in a single query, including the descendant walk.
            inventory = await itemQueryRepository.GetInventoryInfoByGuidAtInstantAsync(
                query.ItemContainerGuid,
                at,
                query.ArticleGuids,
                query.IncludeDescendents,
                cancellationToken);
        }
        else if (query.IncludeDescendents)
        {
            var itemContainerGuids = await itemRepository.GetContainedDescendantGuidsAsync(query.ItemContainerGuid, true, cancellationToken);

            inventory = await itemQueryRepository.GetInventoryInfoByGuidAsync(
                itemContainerGuids, query.ArticleGuids, cancellationToken);
        }
        else
        {
            inventory = await itemQueryRepository.GetInventoryInfoByGuidAsync(
                [query.ItemContainerGuid], query.ArticleGuids, cancellationToken);
        }

        // Event-tracked articles have no item rows, so their stock in the
        // container is computed separately from the movement-event stream and
        // merged with the entity-tracked counts. The event query honours the same
        // container, descendant, article-filter and point-in-time options.
        var eventInventory = await itemQueryRepository.GetEventInventoryInfoByGuidAsync(
            query.ItemContainerGuid,
            query.ArticleGuids,
            query.IncludeDescendents,
            query.At,
            cancellationToken);

        inventory = MergeByArticle(inventory, eventInventory);

        return inventory;
    }

    // An article is tracked either as entity or as event, so the two result sets
    // normally have disjoint article keys; the merge sums defensively by article
    // in case both ever contribute, and drops any entry that nets to zero.
    private static IReadOnlyCollection<ItemContainerInventoryDto> MergeByArticle(
        IReadOnlyCollection<ItemContainerInventoryDto> entityInventory,
        IReadOnlyCollection<ItemContainerInventoryDto> eventInventory)
    {
        return
        [
            .. entityInventory
                .Concat(eventInventory)
                .GroupBy(dto => dto.ArticleGuid)
                .Select(group => new ItemContainerInventoryDto(group.Key, group.Sum(dto => dto.TotalCount)))
                .Where(dto => dto.TotalCount != 0)
        ];
    }
}

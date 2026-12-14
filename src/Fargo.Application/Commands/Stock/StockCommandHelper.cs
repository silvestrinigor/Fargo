using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using UnitsNet;

namespace Fargo.Application.Commands.Stock;

/// <summary>
/// The article, actor and instant a stock command works with, after the checks every stock command shares.
/// </summary>
internal sealed record StockContext(ResolvedActor Actor, Article Article, DateTimeOffset OccurredAt);

/// <summary>
/// What the stock commands share: permission, access and tracking checks, the stock lock with the history horizon,
/// container resolution and the capacity checks.
/// </summary>
internal static class StockCommandHelper
{
    /// <summary>
    /// Checks the permission and the access to the article, requires it to be event-tracked, takes the shared stock
    /// lock of the article and rejects an instant before its stock history horizon.
    /// </summary>
    /// <remarks>
    /// The lock is held until the transaction commits, so a compaction cannot run between the horizon check and the
    /// insert. Callers are transactional commands.
    /// </remarks>
    public static async Task<StockContext> BeginAsync(
        Guid articleGuid,
        DateTimeOffset? occurredAt,
        ActionType permission,
        IActorRepository actorRepository,
        ICurrentActor currentActor,
        IArticleRepository articleRepository,
        IItemStockHistoryRepository stockHistoryRepository,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(permission);

        var article = await articleRepository.GetByGuidAsync(articleGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(article, articleGuid);

        actor.ThrowIfAccessDenied(article);

        if (article.TrackingMode != ArticleTrackingMode.Event)
        {
            throw new FargoApplicationException(
                $"Article '{article.Guid}' is entity-tracked: its stock is recorded through its items, under /items.",
                FargoErrorType.InvalidOperation);
        }

        var instant = occurredAt ?? timeProvider.GetUtcNow();

        // Shared: stock writers do not wait for each other, only for a compaction of the same article. The horizon is
        // read after the lock, so a compaction that committed first is seen.
        await stockHistoryRepository.AcquireArticleStockLockAsync(article.Guid, exclusive: false, cancellationToken);

        if (await stockHistoryRepository.GetHorizonAsync(article.Guid, cancellationToken) is { } horizon && instant < horizon)
        {
            throw new FargoApplicationException(
                $"The event cannot be dated before {horizon:O}, the stock history horizon of article '{article.Guid}': "
                + "older stock events were compacted into opening balances by event retention.",
                FargoErrorType.InvalidOperation);
        }

        return new StockContext(actor, article, instant);
    }

    /// <summary>
    /// Checks the mass and volume <paramref name="quantity"/> of the article adds to <paramref name="container"/>,
    /// when the matching flag is set.
    /// </summary>
    public static async Task ValidateCapacityAsync(
        ItemService itemService,
        IItemRepository itemRepository,
        Item container,
        Article article,
        Scalar quantity,
        bool enforceMaxMass,
        bool enforceMaxVolume,
        CancellationToken cancellationToken)
    {
        if (!enforceMaxMass && !enforceMaxVolume)
        {
            return;
        }

        await itemRepository.AcquireContainerCapacityLockAsync(container.Guid, cancellationToken);

        if (enforceMaxMass)
        {
            await itemService.ValidateMassCapacityAsync(container, ItemService.MassOf(article, quantity.Value), cancellationToken);
        }

        if (enforceMaxVolume)
        {
            await itemService.ValidateVolumeCapacityAsync(container, ItemService.VolumeOf(article, quantity.Value), cancellationToken);
        }
    }
}

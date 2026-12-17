using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Application.Exceptions.Items;
using UnitsNet;

namespace Fargo.Application.Commands.Items;

/// <summary>
/// One component a kit or pack needs per unit.
/// </summary>
internal sealed record AssemblyComponent(Article Article, double Quantity);

/// <summary>
/// What assembling and disassembling share across the item and the event endpoints: the components of a kit or pack,
/// the container checks and the capacity checks.
/// </summary>
internal static class AssemblyHelper
{
    /// <summary>
    /// The components of a kit, or the single source article of a pack, with their quantity per unit. Every component
    /// must share the article's tracking mode, except a cross-mode pack (see <see cref="IsCrossModePack"/>). Fargo
    /// enforces this for new articles but not for older data.
    /// </summary>
    public static async Task<IReadOnlyList<AssemblyComponent>> ResolveComponentsAsync(
        Article article,
        IArticleRepository articleRepository,
        ResolvedActor actor,
        CancellationToken cancellationToken)
    {
        var definitions = article.ArticleType switch
        {
            ArticleType.Kit => article.KitComponents.Select(c => (c.FromArticleGuid, c.Quantity.Value)).ToList(),
            ArticleType.Pack when article.Pack is { } pack => [(pack.FromArticleGuid, pack.Quantity.Value)],
            _ => throw new AssemblyNotKitOrPackFargoApplicationException(article.Guid, article.ArticleType),
        };

        var components = new List<AssemblyComponent>();

        foreach (var (articleGuid, quantity) in definitions.OrderBy(d => d.Item1))
        {
            var component = await articleRepository.GetByGuidAsync(articleGuid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(component, articleGuid);

            actor.ThrowIfAccessDenied(component);

            // A component normally shares the article's tracking mode. The one allowed difference is a cross-mode
            // pack: an entity-tracked pack whose source is event-tracked, which converts bulk event stock into a
            // countable pack item. Kits must stay single-mode.
            var crossModePack = article.ArticleType == ArticleType.Pack
                && article.TrackingMode == ArticleTrackingMode.Entity
                && component.TrackingMode == ArticleTrackingMode.Event;

            if (component.TrackingMode != article.TrackingMode && !crossModePack)
            {
                throw new FargoApplicationException(
                    FargoErrorCodes.ArticleKitComponentsTrackedDifferently,
                    $"Article '{article.Guid}' is {article.TrackingMode}-tracked but its component '{component.Guid}' is {component.TrackingMode}-tracked, so it cannot be assembled.",
                    FargoErrorType.InvalidOperation);
            }

            // Whole units are required by an entity-tracked component, counted as individual items. An event-tracked
            // component, including a cross-mode pack's source, can be a fractional quantity.
            if (component.TrackingMode == ArticleTrackingMode.Entity && quantity % 1 != 0)
            {
                throw new FargoApplicationException(
                    FargoErrorCodes.AssemblyComponentQuantityNotWhole,
                    $"Component '{component.Guid}' needs {quantity} units per kit, which is not a whole number, so entity-tracked stock cannot be assembled.",
                    FargoErrorType.InvalidOperation);
            }

            components.Add(new AssemblyComponent(component, quantity));
        }

        return components;
    }

    /// <summary>
    /// Whether this is a cross-mode pack: an entity-tracked pack built from a single event-tracked source. Such a pack
    /// converts between a pack item and bulk event stock instead of between items.
    /// </summary>
    public static bool IsCrossModePack(Article article, IReadOnlyList<AssemblyComponent> components)
        => article.ArticleType == ArticleType.Pack
            && article.TrackingMode == ArticleTrackingMode.Entity
            && components.Count == 1
            && components[0].Article.TrackingMode == ArticleTrackingMode.Event;

    public static void ThrowIfComponentInactive(IEnumerable<AssemblyComponent> components)
    {
        foreach (var component in components)
        {
            if (!component.Article.IsActive)
            {
                throw new FargoApplicationException(
                    FargoErrorCodes.ArticleInactive,
                    $"Component article '{component.Article.Guid}' is inactive, so new stock of it cannot be created.",
                    FargoErrorType.InvalidOperation);
            }
        }
    }

    public static async Task<Item> ResolveContainerAsync(
        Guid containerGuid,
        IItemRepository itemRepository,
        ResolvedActor actor,
        CancellationToken cancellationToken)
    {
        var container = await itemRepository.GetByGuidAsync(containerGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(container, containerGuid);

        actor.ThrowIfAccessDenied(container);

        if (container.Article.ArticleType != ArticleType.Container)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.ItemNotAContainer,
                $"Item '{containerGuid}' is not a container item.",
                FargoErrorType.InvalidOperation);
        }

        return container;
    }

    /// <summary>
    /// Checks the net mass and volume an assembly or disassembly adds to its container against the container's maximum,
    /// when the matching flag is set. The net is the produced stock minus the consumed stock, so it can be negative.
    /// </summary>
    public static async Task ValidateCapacityAsync(
        ItemService itemService,
        IItemRepository itemRepository,
        Item container,
        ContentsMass addedMass,
        ContentsVolume addedVolume,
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
            await itemService.ValidateMassCapacityAsync(container, addedMass, cancellationToken);
        }

        if (enforceMaxVolume)
        {
            await itemService.ValidateVolumeCapacityAsync(container, addedVolume, cancellationToken);
        }
    }

    /// <summary>
    /// The net mass placing <paramref name="produced"/> and removing <paramref name="consumed"/> adds to a container.
    /// </summary>
    public static ContentsMass NetMass(ContentsMass produced, ContentsMass consumed)
        => new(produced.Total - consumed.Total, produced.UnknownMassCount);

    /// <summary>
    /// The net volume placing <paramref name="produced"/> and removing <paramref name="consumed"/> adds to a container.
    /// </summary>
    public static ContentsVolume NetVolume(ContentsVolume produced, ContentsVolume consumed)
        => new(produced.Total - consumed.Total, produced.UnknownVolumeCount);

    public static double RequireQuantity(Article article, Scalar quantity)
    {
        var units = quantity.Value;

        if (units <= 0)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.StockQuantityNotPositive,
                "The quantity must be greater than zero.",
                FargoErrorType.InvalidOperation);
        }

        if (article.TrackingMode == ArticleTrackingMode.Entity && units % 1 != 0)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.AssemblyUnitsNotWhole,
                "An entity-tracked kit or pack is assembled in whole units.",
                FargoErrorType.InvalidOperation);
        }

        return units;
    }
}

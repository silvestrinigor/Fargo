using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using UnitsNet;

namespace Fargo.Core.Entities.Items;

/// <summary>
/// Item rules that need repository access and so cannot be enforced by <see cref="Item"/>.
/// </summary>
public sealed class ItemService(IItemRepository itemRepository)
{
    /// <remarks>
    /// Call before <see cref="Item.PlaceInsideContainer(Item)"/>, which cannot detect indirect
    /// cycles because that requires reading other items.
    /// </remarks>
    /// <exception cref="FargoCoreException">
    /// The assignment would create a circular containment hierarchy.
    /// </exception>
    public async Task ValidateParentItemContainerHierarchyAssignmentAsync(
        Item parentContainerItem,
        Item memberItem,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parentContainerItem);

        ArgumentNullException.ThrowIfNull(memberItem);

        var createsCircularHierarchy = await CreatesCircularHierarchyAsync(
            parentContainerItem, memberItem.Guid, cancellationToken);

        if (createsCircularHierarchy)
        {
            throw new FargoCoreException(
                $"Item '{memberItem.Guid}' cannot be assigned to parent container '{parentContainerItem.Guid}' because this would create a circular containment hierarchy.",
                FargoErrorType.InvalidOperation);
        }
    }

    /// <summary>
    /// Checks the member item against the container article's allow-list and per-article maximum
    /// quantity.
    /// </summary>
    /// <remarks>
    /// No check is done when the container defines no allow-list. The container article and its
    /// allow-list (<c>Article.Container.AllowedArticles</c>) must be loaded on
    /// <paramref name="parentContainerItem"/>; the repository is only used to count the article's
    /// existing direct contents when a maximum quantity applies.
    /// </remarks>
    /// <exception cref="FargoCoreException">
    /// The member's article is not in the allow-list, or placing the item would exceed the
    /// article's maximum quantity for the container.
    /// </exception>
    public async Task ValidateAllowedInContainerAsync(
        Item parentContainerItem,
        Item memberItem,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parentContainerItem);

        ArgumentNullException.ThrowIfNull(memberItem);

        var container = parentContainerItem.Article.Container;

        // A non-container parent is rejected in Item.PlaceInsideContainer; guard defensively here.
        if (container is null)
        {
            return;
        }

        var allowedArticles = container.AllowedArticles;

        if (allowedArticles.Count == 0)
        {
            return;
        }

        var allowed = allowedArticles.FirstOrDefault(a => a.AllowedArticleGuid == memberItem.ArticleGuid) ?? throw new FargoCoreException(
                $"Item '{memberItem.Guid}' cannot be placed inside container '{parentContainerItem.Guid}' because its article '{memberItem.ArticleGuid}' is not in the container's allowed articles.",
                FargoErrorType.InvalidOperation);
        if (allowed.MaxQuantity is not { } maxQuantity)
        {
            return;
        }

        // The item being placed is not counted as a direct child yet, so add one for it.
        var currentCount = await itemRepository.CountDirectChildrenByArticleAsync(
            parentContainerItem.Guid, memberItem.ArticleGuid, cancellationToken);

        var resultingCount = currentCount + 1;

        if (resultingCount > maxQuantity.Value)
        {
            throw new FargoCoreException(
                $"Item '{memberItem.Guid}' cannot be placed inside container '{parentContainerItem.Guid}' because it would exceed the maximum allowed quantity ({maxQuantity.Value}) of article '{memberItem.ArticleGuid}' for the container.",
                FargoErrorType.InvalidOperation);
        }
    }

    /// <summary>
    /// The mass that placing <paramref name="memberItem"/> adds to a container: its article's mass and, for a container,
    /// everything inside it at any depth.
    /// </summary>
    public async Task<ContentsMass> GetPlacedMassAsync(Item memberItem, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(memberItem);

        var own = MassOf(memberItem.Article, 1);

        if (memberItem.Article.ArticleType != ArticleType.Container)
        {
            return own;
        }

        return own + await itemRepository.GetContentsMassAsync(memberItem.Guid, includeDescendants: true, cancellationToken);
    }

    /// <summary>
    /// The mass of <paramref name="quantity"/> units of <paramref name="article"/>, zero (and reported) when the
    /// article has no mass.
    /// </summary>
    public static ContentsMass MassOf(Article article, double quantity)
    {
        ArgumentNullException.ThrowIfNull(article);

        return article.Mass is { } unitMass
            ? new ContentsMass(unitMass * Math.Max(quantity, 0), 0)
            : new ContentsMass(Mass.Zero, 1);
    }

    /// <summary>
    /// Checks that <paramref name="added"/> fits in the container's maximum mass, on top of what is already inside it.
    /// Does nothing when the container has no maximum mass.
    /// </summary>
    /// <remarks>
    /// Everything inside the container counts, including the contents of the containers already inside it. Take
    /// <see cref="IItemRepository.AcquireContainerCapacityLockAsync"/> first, so a concurrent placement into the same
    /// container cannot pass on the same contents. A change inside a nested container is not serialized by that lock.
    /// </remarks>
    /// <exception cref="FargoCoreException">The container would exceed its maximum mass.</exception>
    public async Task ValidateMassCapacityAsync(
        Item parentContainerItem,
        ContentsMass added,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parentContainerItem);

        ArgumentNullException.ThrowIfNull(added);

        if (parentContainerItem.Article.Container?.MaxMass is not { } maxMass)
        {
            return;
        }

        var current = await itemRepository.GetContentsMassAsync(parentContainerItem.Guid, includeDescendants: true, cancellationToken);

        var projected = current + added;

        if (projected.Total > maxMass)
        {
            var unknown = projected.UnknownMassCount == 0
                ? string.Empty
                : $" {projected.UnknownMassCount} of the items or articles have no mass and count as zero.";

            throw new FargoCoreException(
                $"Container '{parentContainerItem.Guid}' would hold {projected.Total.ToUnit(maxMass.Unit)}, more than its maximum mass of {maxMass}.{unknown}",
                FargoErrorType.InvalidOperation);
        }
    }

    /// <summary>
    /// The volume that placing <paramref name="memberItem"/> adds to a container: the volume of its article. A
    /// container takes its own volume only, because what is inside it stands in it.
    /// </summary>
    public static ContentsVolume GetPlacedVolume(Item memberItem)
    {
        ArgumentNullException.ThrowIfNull(memberItem);

        return VolumeOf(memberItem.Article, 1);
    }

    /// <summary>
    /// The volume of <paramref name="quantity"/> units of <paramref name="article"/>, zero (and reported) when the
    /// article has no volume.
    /// </summary>
    public static ContentsVolume VolumeOf(Article article, double quantity)
    {
        ArgumentNullException.ThrowIfNull(article);

        return article.Volume is { } volume
            ? new ContentsVolume(volume * Math.Max(quantity, 0), 0)
            : new ContentsVolume(Volume.Zero, 1);
    }

    /// <summary>
    /// Checks that <paramref name="added"/> fits in the container's maximum volume, on top of what is directly inside it.
    /// Does nothing when the container has no maximum volume.
    /// </summary>
    /// <remarks>
    /// Only the direct contents count, each with its own volume: stock is not stacked, and what is inside a nested
    /// container stands in that container. Take <see cref="IItemRepository.AcquireContainerCapacityLockAsync"/> first, so
    /// a concurrent placement into the same container cannot pass on the same contents.
    /// </remarks>
    /// <exception cref="FargoCoreException">The container would exceed its maximum volume.</exception>
    public async Task ValidateVolumeCapacityAsync(
        Item parentContainerItem,
        ContentsVolume added,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parentContainerItem);

        ArgumentNullException.ThrowIfNull(added);

        if (parentContainerItem.Article.Container?.MaxVolume is not { } maxVolume)
        {
            return;
        }

        var current = await itemRepository.GetDirectContentsVolumeAsync(parentContainerItem.Guid, cancellationToken);

        var projected = current + added;

        if (projected.Total > maxVolume)
        {
            var unknown = projected.UnknownVolumeCount == 0
                ? string.Empty
                : $" {projected.UnknownVolumeCount} of the items or articles have no volume and count as zero.";

            throw new FargoCoreException(
                $"Container '{parentContainerItem.Guid}' would hold {projected.Total.ToUnit(maxVolume.Unit)}, more than its maximum volume of {maxVolume}.{unknown}",
                FargoErrorType.InvalidOperation);
        }
    }

    private async Task<bool> CreatesCircularHierarchyAsync(
        Item candidateParentContainer,
        Guid memberItemGuid,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(candidateParentContainer);

        if (candidateParentContainer.Guid == memberItemGuid)
        {
            return true;
        }

        var descendantItemGuids =
            await itemRepository.GetContainedDescendantGuidsAsync(
                memberItemGuid, false, cancellationToken);

        return descendantItemGuids.Contains(candidateParentContainer.Guid);
    }
}

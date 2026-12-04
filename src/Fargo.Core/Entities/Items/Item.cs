using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Partitions;

namespace Fargo.Core.Entities.Items;

/// <summary>
/// An individual physical unit of an <see cref="Article"/>.
/// </summary>
/// <remarks>
/// An item defines its own partition scope independently of its article: a user may access it if
/// it has no partition (public) or if they have access to at least one of its own partitions.
/// Every item belongs to the global partition, which cannot be removed.
/// </remarks>
public class Item : Entity, IPartitionedGuidsReadOnly, IConcurrencyVersioned
{
    public Guid ArticleGuid { get; private init; }

    public Article Article { get; private init; }

    /// <summary>
    /// <see langword="null"/> when the item is not placed inside another item.
    /// </summary>
    public Guid? ParentItemContainerGuid { get; private set; }

    /// <summary>
    /// <see langword="null"/> when the item is not placed inside another item.
    /// </summary>
    public Item? ParentItemContainer { get; private set; }

    /// <summary>
    /// A fixed item can be neither moved into another container nor removed from its container.
    /// </summary>
    public bool IsFixed { get; private set; } = false;

    /// <summary>
    /// A lost item is in no container and cannot be moved until it is found, see <see cref="MarkLost"/>.
    /// </summary>
    public ItemStatus Status { get; private set; } = ItemStatus.Active;

    /// <summary>
    /// The container the item was in when it was lost, so finding it can put it back. <see langword="null"/> when the
    /// item is not lost or was loose. Not a foreign key: the container can be deleted while the item is lost.
    /// </summary>
    public Guid? LostFromContainerGuid { get; private set; }

    /// <summary>
    /// When the unit was produced, given when it was created. <see langword="null"/> when it is not known. It is not the
    /// time the item was created in the system, and it cannot be changed afterwards.
    /// </summary>
    public DateTimeOffset? ProducedAt { get; private init; }

    /// <summary>
    /// When the item expires: <see cref="ProducedAt"/> plus the shelf life of its article. <see langword="null"/> when
    /// either is unknown, which means the item does not expire.
    /// </summary>
    /// <remarks>
    /// Stored, so it can be filtered and sorted. It follows the shelf life of the article, which the database keeps
    /// up to date when the shelf life changes.
    /// </remarks>
    public DateTimeOffset? ExpiresAt { get; private set; }

    /// <summary>
    /// When the expiry of the item was recorded, so it is reported once. <see langword="null"/> until then.
    /// </summary>
    public DateTimeOffset? ExpiredNotifiedAt { get; private set; }
    public IReadOnlyCollection<ItemPartition> Partitions => partitions;

    public IReadOnlyCollection<Guid> PartitionGuids => [.. partitions.Select(p => p.PartitionGuid)];

    private readonly List<ItemPartition> partitions = [];

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    // Required by EF Core.
    private Item()
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    {
        EntityType = EntityType.Item;
    }

    private Item(Article article, DateTimeOffset? producedAt)
    {
        ArgumentNullException.ThrowIfNull(article);

        EntityType = EntityType.Item;

        article.ThrowIfInactive("to create an item");

        if (article.TrackingMode != ArticleTrackingMode.Entity)
        {
            throw new FargoCoreException(
                $"An item cannot be created for article '{article.Guid}' because it is not entity-tracked. Event-tracked articles record stock through movement events instead of individual items.",
                FargoErrorType.InvalidOperation);
        }

        Article = article;
        ArticleGuid = article.Guid;

        ProducedAt = producedAt;
        ExpiresAt = ExpirationOf(producedAt, article.ShelfLife);

        partitions.Add(new ItemPartition(this, FargoCoreWellKnowGuids.GlobalPartitionGuid));
    }

    /// <param name="producedAt">When the unit was produced, if it is known. Without it the item does not expire.</param>
    /// <exception cref="FargoCoreException">
    /// The article is not entity-tracked.
    /// </exception>
    public static Item CreateItem(Article article, DateTimeOffset? producedAt = null)
        => new(article, producedAt);

    /// <summary>
    /// The expiry of a unit produced at <paramref name="producedAt"/> from an article with the given shelf life.
    /// </summary>
    public static DateTimeOffset? ExpirationOf(DateTimeOffset? producedAt, TimeSpan? shelfLife)
        => producedAt is { } produced && shelfLife is { } life ? produced + life : null;

    /// <summary>
    /// Records that the expiry of the item was reported. Idempotent: the first instant is kept.
    /// </summary>
    public void MarkExpiredNotified(DateTimeOffset at)
    {
        ExpiredNotifiedAt ??= at;
    }

    /// <summary>
    /// Places the item inside a container item and records a movement.
    /// </summary>
    /// <remarks>
    /// Checks only what the item and the parent show: the parent is not the item itself, is a
    /// container article, and the item is not fixed. Checks that traverse the hierarchy, such as
    /// indirect circular references, are done by <see cref="ItemService"/>.
    /// </remarks>
    /// <exception cref="FargoCoreException">
    /// The parent is the item itself or not a container, the parent is lost, the item is lost, or the item is fixed.
    /// </exception>
    public void PlaceInsideContainer(Item parentItemContainer)
    {
        ArgumentNullException.ThrowIfNull(parentItemContainer);

        if (parentItemContainer.Guid == Guid)
        {
            throw new FargoCoreException($"Item '{Guid}' cannot be its own parent container.", FargoErrorType.InvalidOperation);
        }

        if (parentItemContainer.Article.ArticleType != ArticleType.Container)
        {
            throw new FargoCoreException(
                $"Item '{parentItemContainer.Guid}' is not a container item.", FargoErrorType.InvalidOperation);
        }

        if (parentItemContainer.Status == ItemStatus.Lost)
        {
            throw new FargoCoreException(
                $"Container '{parentItemContainer.Guid}' is lost, so nothing can be placed inside it.",
                FargoErrorType.InvalidOperation);
        }

        if (Status == ItemStatus.Lost)
        {
            throw new FargoCoreException(
                $"The lost item {Guid} cannot be moved to container {parentItemContainer.Guid}. Mark it found first.",
                FargoErrorType.InvalidOperation);
        }

        if (IsFixed)
        {
            throw new FargoCoreException(
                $"The fixed item {Guid} cannot be moved to container {parentItemContainer.Guid}.",
                FargoErrorType.InvalidOperation);
        }

        ParentItemContainer = parentItemContainer;

        ParentItemContainerGuid = parentItemContainer.Guid;
    }

    /// <summary>
    /// Clears the parent container and records a movement with no destination.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The item is fixed.
    /// </exception>
    public void RemoveFromContainers()
    {
        if (IsFixed)
        {
            throw new FargoCoreException(
                $"The fixed item {Guid} cannot be removed from container.",
                FargoErrorType.InvalidOperation);
        }

        ParentItemContainer = null;

        ParentItemContainerGuid = null;
    }

    /// <summary>
    /// Takes the item out of its container and marks it lost, remembering the container so finding it can put it back.
    /// What is inside a lost container stays inside it, so nothing else changes.
    /// </summary>
    /// <remarks>
    /// Idempotent. Call <see cref="ArticleItemEvent"/> factories for the record of the loss with the parent the item had.
    /// </remarks>
    /// <exception cref="FargoCoreException">The item is fixed, which cannot be removed from its container.</exception>
    public void MarkLost()
    {
        if (Status == ItemStatus.Lost)
        {
            return;
        }

        if (IsFixed)
        {
            throw new FargoCoreException(
                $"The fixed item {Guid} cannot be marked lost. Unfix it first.",
                FargoErrorType.InvalidOperation);
        }

        LostFromContainerGuid = ParentItemContainerGuid;

        ParentItemContainer = null;

        ParentItemContainerGuid = null;

        Status = ItemStatus.Lost;
    }

    /// <summary>
    /// Marks the item found, and places it inside <paramref name="destination"/> when one is given. Without one the
    /// item is loose.
    /// </summary>
    /// <remarks>
    /// Idempotent: an item that is not lost is left as it is. As for any placement, checks that read other items, such
    /// as cycles and the allow-list, are done by <see cref="ItemService"/>.
    /// </remarks>
    /// <exception cref="FargoCoreException">The destination cannot hold the item, see <see cref="PlaceInsideContainer"/>.</exception>
    public void MarkFound(Item? destination)
    {
        if (Status != ItemStatus.Lost)
        {
            return;
        }

        Status = ItemStatus.Active;

        LostFromContainerGuid = null;

        if (destination is not null)
        {
            PlaceInsideContainer(destination);
        }
    }

    /// <remarks>
    /// Idempotent; the parent container is unchanged.
    /// </remarks>
    public void Fix()
    {
        IsFixed = true;
    }

    /// <remarks>
    /// Idempotent; the parent container is unchanged.
    /// </remarks>
    public void Unfix()
    {
        IsFixed = false;
    }

    /// <remarks>
    /// Idempotent: nothing happens if the item already has the partition.
    /// </remarks>
    public void AddPartition(Partition partition)
    {
        ArgumentNullException.ThrowIfNull(partition);

        if (partitions.Any(p => p.PartitionGuid == partition.Guid))
        {
            return;
        }

        partitions.Add(new ItemPartition(this, partition));
    }

    /// <remarks>
    /// Nothing happens if the item does not have the partition.
    /// </remarks>
    /// <exception cref="FargoCoreException">
    /// <paramref name="partitionGuid"/> is the global partition, which is mandatory.
    /// </exception>
    public void RemovePartition(Guid partitionGuid)
    {
        if (partitionGuid == FargoCoreWellKnowGuids.GlobalPartitionGuid)
        {
            throw new FargoCoreException(
                "The global partition is mandatory and cannot be removed from an item.",
                FargoErrorType.InvalidOperation);
        }

        partitions.RemoveAll(p => p.PartitionGuid == partitionGuid);
    }
}

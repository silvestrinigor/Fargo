using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Exceptions.Items;
using Fargo.Core.Informations;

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
    /// A lost item is one that cannot be found right now. It keeps its container and can still be moved; losing it
    /// and finding it only change <see cref="Status"/>. It does not count as stock while lost. See <see cref="MarkLost"/>.
    /// </summary>
    public ItemStatus Status { get; private set; } = ItemStatus.Active;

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

    /// <summary>
    /// The item's own optional name, separate from the article name so one unit can be labelled without affecting
    /// the others. <see langword="null"/> when it has none; the web app shows it in place of the article name and the
    /// identifier when it is set.
    /// </summary>
    public Name? Name { get; private set; }

    /// <summary>
    /// An optional free-text note for this individual unit, empty by default.
    /// </summary>
    public Description Description { get; private set; } = Description.Empty;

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
                FargoErrorCodes.ItemNotEntityTracked,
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

    public const int NameMaxLength = 100;

    /// <summary>
    /// Sets the item's own name. Optional: the name is trimmed, and a blank value clears it to <see langword="null"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">The name is longer than <see cref="NameMaxLength"/>, or the item is consumed.</exception>
    public void SetName(string? name)
    {
        ThrowIfConsumed("renamed");

        var trimmed = (name ?? string.Empty).Trim();

        if (trimmed.Length == 0)
        {
            Name = null;

            return;
        }

        if (trimmed.Length > NameMaxLength)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ItemNameTooLong,
                $"The item name cannot be longer than {NameMaxLength} characters.",
                FargoErrorType.InvalidOperation);
        }

        Name = new Fargo.Core.Informations.Name(trimmed);
    }

    /// <exception cref="FargoCoreException">The item is consumed.</exception>
    public void SetDescription(Description description)
    {
        ThrowIfConsumed("renamed");

        Description = description;
    }

    /// <summary>
    /// Places the item inside a container item and records a movement.
    /// </summary>
    /// <remarks>
    /// Checks only what the item and the parent show: the parent is not the item itself, is a
    /// container article, and the item is not fixed. Checks that traverse the hierarchy, such as
    /// indirect circular references, are done by <see cref="ItemService"/>. Placing an item into a lost
    /// container is allowed: the item then counts as lost like everything else inside it, until the
    /// container is found or the item is taken out.
    /// </remarks>
    /// <exception cref="FargoCoreException">
    /// The parent is the item itself or not a container, or the item is fixed.
    /// </exception>
    public void PlaceInsideContainer(Item parentItemContainer)
    {
        ArgumentNullException.ThrowIfNull(parentItemContainer);

        ThrowIfConsumed("moved");

        if (parentItemContainer.Guid == Guid)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ItemOwnParent,
                $"Item '{Guid}' cannot be its own parent container.",
                FargoErrorType.InvalidOperation);
        }

        if (parentItemContainer.Article.ArticleType != ArticleType.Container)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ItemNotAContainer,
                $"Item '{parentItemContainer.Guid}' is not a container item.",
                FargoErrorType.InvalidOperation);
        }

        if (IsFixed)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ItemFixedCannotMove,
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
        ThrowIfConsumed("removed from its container");

        if (IsFixed)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ItemFixedCannotMove,
                $"The fixed item {Guid} cannot be removed from container.",
                FargoErrorType.InvalidOperation);
        }

        ParentItemContainer = null;

        ParentItemContainerGuid = null;
    }

    /// <summary>
    /// Marks the item lost. It keeps its container and position; only <see cref="Status"/> changes. A lost item does
    /// not count as stock and is hidden from listings by default, but it can still be moved.
    /// </summary>
    /// <remarks>
    /// Idempotent. Record the loss with the <see cref="Fargo.Core.Events.StockEvent"/> factory, which keeps the container the item
    /// was in.
    /// </remarks>
    public void MarkLost()
    {
        ThrowIfConsumed("marked lost");

        Status = ItemStatus.Lost;
    }

    /// <summary>
    /// Marks the item found, leaving it where it is. Only <see cref="Status"/> changes.
    /// </summary>
    /// <remarks>
    /// Idempotent: an item that is not lost is left as it is.
    /// </remarks>
    public void MarkFound()
    {
        if (Status != ItemStatus.Lost)
        {
            return;
        }

        Status = ItemStatus.Active;
    }

    /// <summary>
    /// Consumes the item as a component of <paramref name="kitItem"/> while a kit is assembled: it enters the kit item
    /// and its status becomes <see cref="ItemStatus.Consumed"/>. It then counts as no stock and cannot change again
    /// until it is restored by disassembly.
    /// </summary>
    /// <remarks>
    /// Placing an item inside a kit item, which is not a container, is allowed only here. The instant and the container
    /// the component left are recorded in the <see cref="Fargo.Core.Events.ItemEventType.Consumed"/> and the stock
    /// <see cref="Fargo.Core.Events.StockEventType.StockConsumed"/> events, so the item keeps no extra field.
    /// </remarks>
    /// <exception cref="FargoCoreException">The item is not active, is the kit item itself, or is fixed.</exception>
    public void Consume(Item kitItem)
    {
        ArgumentNullException.ThrowIfNull(kitItem);

        if (kitItem.Guid == Guid)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ItemConsumedIntoItself,
                $"Item '{Guid}' cannot be consumed into itself.",
                FargoErrorType.InvalidOperation);
        }

        if (Status != ItemStatus.Active)
        {
            throw new ItemNotActiveFargoCoreException(Guid, Status);
        }

        if (IsFixed)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ItemFixedCannotBeConsumed,
                $"The fixed item {Guid} cannot be consumed.",
                FargoErrorType.InvalidOperation);
        }

        ParentItemContainer = kitItem;
        ParentItemContainerGuid = kitItem.Guid;
        Status = ItemStatus.Consumed;
    }

    /// <summary>
    /// Consumes the item into event-tracked stock when its cross-mode pack is disassembled: its status becomes
    /// <see cref="ItemStatus.Consumed"/> and it leaves its container. Unlike <see cref="Consume"/> it has no parent
    /// kit item; it counts as no stock and cannot change until a later assembly restores it with <see cref="Restore"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">The item is not active or is fixed.</exception>
    public void ConsumeIntoStock()
    {
        if (Status != ItemStatus.Active)
        {
            throw new ItemNotActiveFargoCoreException(Guid, Status);
        }

        if (IsFixed)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ItemFixedCannotBeConsumed,
                $"The fixed item {Guid} cannot be consumed.",
                FargoErrorType.InvalidOperation);
        }

        ParentItemContainer = null;
        ParentItemContainerGuid = null;
        Status = ItemStatus.Consumed;
    }

    /// <summary>
    /// Restores a consumed item into <paramref name="container"/>: its status becomes <see cref="ItemStatus.Active"/>
    /// again and it enters the container. Used when a kit is disassembled and when a cross-mode pack item is assembled
    /// again from event stock.
    /// </summary>
    /// <exception cref="FargoCoreException">The item is not consumed, or the destination is not a container item.</exception>
    public void Restore(Item container)
    {
        ArgumentNullException.ThrowIfNull(container);

        if (Status != ItemStatus.Consumed)
        {
            throw new ItemNotConsumedFargoCoreException(Guid, Status);
        }

        if (container.Article.ArticleType != ArticleType.Container)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ItemNotAContainer,
                $"Item '{container.Guid}' is not a container item.",
                FargoErrorType.InvalidOperation);
        }

        Status = ItemStatus.Active;
        ParentItemContainer = container;
        ParentItemContainerGuid = container.Guid;
    }

    /// <summary>
    /// A consumed component belongs to its kit item until the kit is disassembled, so it cannot be deleted on its own.
    /// </summary>
    /// <exception cref="FargoCoreException">The item is consumed.</exception>
    public void ValidateCanBeDeleted() => ThrowIfConsumed("deleted");

    private void ThrowIfConsumed(string action)
    {
        if (Status == ItemStatus.Consumed)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ItemConsumedCannotBeChanged,
                $"The consumed item {Guid} cannot be {action} until it is restored by disassembly.",
                FargoErrorType.InvalidOperation);
        }
    }

    /// <remarks>
    /// Idempotent; the parent container is unchanged.
    /// </remarks>
    public void Fix()
    {
        ThrowIfConsumed("fixed");

        IsFixed = true;
    }

    /// <remarks>
    /// Idempotent; the parent container is unchanged.
    /// </remarks>
    public void Unfix()
    {
        ThrowIfConsumed("unfixed");

        IsFixed = false;
    }

    /// <remarks>
    /// Idempotent: nothing happens if the item already has the partition.
    /// </remarks>
    public void AddPartition(Partition partition)
    {
        ArgumentNullException.ThrowIfNull(partition);

        ThrowIfConsumed("re-partitioned");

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
        ThrowIfConsumed("re-partitioned");

        if (partitionGuid == FargoCoreWellKnowGuids.GlobalPartitionGuid)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ItemGlobalPartitionRequired,
                "The global partition is mandatory and cannot be removed from an item.",
                FargoErrorType.InvalidOperation);
        }

        partitions.RemoveAll(p => p.PartitionGuid == partitionGuid);
    }
}

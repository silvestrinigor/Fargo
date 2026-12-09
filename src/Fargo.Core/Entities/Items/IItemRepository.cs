namespace Fargo.Core.Entities.Items;

public interface IItemRepository
{
    Task<Item?> GetByGuidAsync(Guid itemGuid, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the identifiers of the container items nested at any depth inside a container.
    /// </summary>
    /// <remarks>
    /// Non-container descendants are ignored. Returns an empty collection when the item is not a
    /// container. <paramref name="includeRoot"/> adds the item itself to the result.
    /// </remarks>
    Task<IReadOnlyCollection<Guid>> GetContainedDescendantGuidsAsync(
        Guid itemContainerGuid,
        bool includeRoot = true,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets every item nested at any depth inside a container, of any article type. The container
    /// itself is not included.
    /// </summary>
    Task<IReadOnlyCollection<ContainedItem>> GetContainedItemsAsync(
        Guid itemContainerGuid,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts the items of an article placed directly inside a container; items nested in
    /// descendant containers are not counted.
    /// </summary>
    Task<int> CountDirectChildrenByArticleAsync(
        Guid itemContainerGuid,
        Guid articleGuid,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The mass of what is inside a container: the items placed in it and the event-tracked stock recorded in it.
    /// With <paramref name="includeDescendants"/>, also what is inside its nested containers. The container itself is
    /// not counted.
    /// </summary>
    /// <remarks>
    /// Each item counts as the mass of its article, and event-tracked stock as its net quantity times the article's
    /// mass (a negative net counts as zero). Items and articles without a mass count as zero and are counted in
    /// <see cref="ContentsMass.UnknownMassCount"/>. Read from the stored figure of each container, so the cost does
    /// not grow with the number of items; a container whose figure is waiting to be recalculated is calculated on the
    /// spot, so the result reflects every committed change. Zero for an item that is not a container.
    /// </remarks>
    Task<ContentsMass> GetContentsMassAsync(
        Guid itemContainerGuid,
        bool includeDescendants,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The volume of what is directly inside a container: the volumes of its items and of its event-tracked
    /// stock. What is inside a nested container is not counted, because it stands in that container.
    /// </summary>
    /// <remarks>
    /// An item counts as the volume of its article, and event-tracked stock as its net quantity times it. Items
    /// and articles without a volume count as zero and are counted in <see cref="ContentsVolume.UnknownVolumeCount"/>.
    /// Read from the stored figure, calculated on the spot when it is waiting to be recalculated, like
    /// <see cref="GetContentsMassAsync"/>. Zero for an item that is not a container.
    /// </remarks>
    Task<ContentsVolume> GetDirectContentsVolumeAsync(
        Guid itemContainerGuid,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The mass of everything inside a container at any depth, with the age of the stored figures behind it.
    /// <see langword="null"/> when the item does not exist or is not a container.
    /// </summary>
    Task<ContainerContents?> GetContainerContentsAsync(
        Guid itemContainerGuid,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes up to <paramref name="batchSize"/> items whose expiry is at or before <paramref name="now"/> and was
    /// not reported yet, oldest expiry first, and locks them until the transaction ends. Lost items are included,
    /// because a lost item still expires. Items another process holds are skipped, so two instances never take the
    /// same item. It must be called inside a transaction.
    /// </summary>
    Task<IReadOnlyList<Item>> TakeExpiredAsync(DateTimeOffset now, int batchSize, CancellationToken cancellationToken = default);

    /// <summary>
    /// Of the given items, the ones that sit directly or nested inside a container whose own status is lost. An item's
    /// own status is not considered, only its containers'.
    /// </summary>
    Task<IReadOnlySet<Guid>> GetGuidsInsideLostContainerAsync(
        IReadOnlyCollection<Guid> itemGuids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The net quantity of an event-tracked article recorded in one container: what entered it minus what left it, by
    /// the direction of every stock event. What is in nested containers is not counted.
    /// </summary>
    Task<double> GetEventNetQuantityAsync(
        Guid articleGuid,
        Guid itemContainerGuid,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes a transaction-scoped lock on the stock of one article in one container, so two assemblies cannot both use
    /// the same stock. It must be called inside a transaction.
    /// </summary>
    Task AcquireArticleStockInContainerLockAsync(
        Guid articleGuid,
        Guid itemContainerGuid,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes up to <paramref name="count"/> active, unfixed items of an article placed directly inside a container,
    /// the soonest to expire first and those that never expire last. A container item that still has contents is not
    /// taken. The items are tracked, with their article.
    /// </summary>
    Task<IReadOnlyList<Item>> GetAssemblableItemsAsync(
        Guid articleGuid,
        Guid itemContainerGuid,
        int count,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The consumed items held inside a kit item, tracked and with their article. Empty when the kit item was not
    /// assembled by Fargo.
    /// </summary>
    Task<IReadOnlyList<Item>> GetConsumedComponentsAsync(Guid kitItemGuid, CancellationToken cancellationToken = default);
    /// <summary>
    /// Takes a transaction-scoped lock on the mass capacity of one container, so two placements that check its
    /// maximum mass cannot both pass on the same contents. It must be called inside a transaction.
    /// </summary>
    Task AcquireContainerCapacityLockAsync(Guid itemContainerGuid, CancellationToken cancellationToken = default);

    /// <remarks>
    /// Not persisted until the unit of work completes.
    /// </remarks>
    void Add(Item item);

    /// <remarks>
    /// Not persisted until the unit of work completes.
    /// </remarks>
    void Remove(Item item);

    /// <summary>
    /// Acquires one global, transaction-scoped exclusive lock that serializes container-into-container
    /// moves. It must be called inside a transaction and is released when the transaction ends.
    /// </summary>
    /// <remarks>
    /// Validating that a move creates no circular containment reads other items, so two concurrent
    /// moves could each pass and together create a cycle. A cycle can span containers whose paths
    /// only share an interior node, so a per-container key would not serialize the conflicting
    /// moves; one global lock is correct for cycles of any size. Only moving a non-fixed container
    /// item can create a cycle, so the common leaf-item move never takes it.
    /// </remarks>
    Task AcquireContainmentLockAsync(CancellationToken cancellationToken = default);
}

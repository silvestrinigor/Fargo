using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Units;
using UnitsNet;

namespace Fargo.Core.Events;

/// <summary>
/// Something that happened to an item: it was created, moved, lost, found or expired, its partitions changed, or its
/// capacity band changed (container items only). It also records the event-tracked stock of a container, which has no
/// item of its own: those events belong to the container. Append-only history owned by the item: deleting it deletes its
/// events, so there is no deletion event.
/// </summary>
/// <remarks>
/// <para>
/// Seeing the events of an item needs access to the item.
/// </para>
/// <para>
/// A stock move is two events, one owned by the origin container and one by the destination, with the same
/// <see cref="CorrelationGuid"/>.
/// </para>
/// </remarks>
public class ItemEvent : Event
{
    public Guid ItemGuid { get; private init; }

    public Item Item { get; private init; }

    public ItemEventType ItemEventType { get; private init; }

    /// <summary>
    /// The container the item left. <see langword="null"/> when it was loose, and for the types that record no movement.
    /// Not a foreign key, so the event keeps naming a container after it is deleted.
    /// </summary>
    public Guid? FromItemContainerGuid { get; private init; }

    /// <summary>
    /// The container the item entered. <see langword="null"/> when it is loose, and for the types that record no
    /// movement. Not a foreign key, so the event keeps naming a container after it is deleted.
    /// </summary>
    public Guid? ToItemContainerGuid { get; private init; }

    /// <summary>
    /// The band the container was reported in before. <see langword="null"/> unless the type is
    /// <see cref="ItemEventType.CapacityChanged"/>.
    /// </summary>
    public CapacityBand? PreviousBand { get; private init; }

    /// <summary>
    /// The band the container is in now. <see langword="null"/> unless the type is
    /// <see cref="ItemEventType.CapacityChanged"/>.
    /// </summary>
    public CapacityBand? NewBand { get; private init; }

    /// <summary>
    /// The mass inside the container, nested containers included, when the event was recorded.
    /// <see langword="null"/> unless the type is <see cref="ItemEventType.CapacityChanged"/>.
    /// </summary>
    public Mass? UsedMass => MeasurementUnits.ToMass(usedMassValue, usedMassUnit);

    /// <summary>
    /// The maximum mass of the container when the event was recorded, in its own unit.
    /// <see langword="null"/> unless the type is <see cref="ItemEventType.CapacityChanged"/>.
    /// </summary>
    public Mass? MaxMass => MeasurementUnits.ToMass(maxMassValue, maxMassUnit);

    /// <summary>
    /// For an <see cref="ItemEventType.Expired"/> event, whether the item had its own lost status when it expired.
    /// <see langword="null"/> for every other type.
    /// </summary>
    public bool? ExpiredWhileLost { get; private init; }

    /// <summary>
    /// For an <see cref="ItemEventType.Expired"/> event, whether the item was inside a lost container when it expired,
    /// so it was not counting as stock. <see langword="null"/> for every other type.
    /// </summary>
    public bool? ExpiredInsideLostContainer { get; private init; }

    /// <summary>
    /// For a stock event, the article whose stock changed. <see langword="null"/> for every other type.
    /// </summary>
    public Guid? ArticleGuid { get; private init; }

    /// <summary>
    /// For a stock event, the quantity that changed. It is always strictly positive: whether it adds or takes away is
    /// <see cref="StockEffect"/>. <see langword="null"/> for every other type.
    /// </summary>
    public Scalar? Quantity { get; private init; }

    /// <summary>
    /// For a stock event, whether it increased or decreased the own stock of the container that owns it, nested containers not included.
    /// <see langword="null"/> for every other type.
    /// </summary>
    public StockEffect? StockEffect { get; private init; }

    /// <summary>
    /// Groups the events of one operation: the two halves of a stock move, or the events of one kit assembly. It is
    /// not unique. <see langword="null"/> when the event stands alone.
    /// </summary>
    public Guid? CorrelationGuid { get; private init; }

    // Stored as a value and a MassUnitType, like the maximum mass of a container article.
    private double? usedMassValue;

    private MassUnitType? usedMassUnit;

    private double? maxMassValue;

    private MassUnitType? maxMassUnit;

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    // Required by EF Core.
    private ItemEvent() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

    private ItemEvent(Item item, ItemEventType type, DateTimeOffset occurredAt, Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(item);

        EventType = EventType.Container;

        ItemGuid = item.Guid;
        Item = item;

        ItemEventType = type;

        OccurredAt = occurredAt;
        ActorGuid = actorGuid;
    }

    private ItemEvent(
        Item container,
        CapacityBand previousBand,
        CapacityBand newBand,
        Mass usedMass,
        Mass maxMass,
        DateTimeOffset occurredAt,
        Guid actorGuid)
        : this(container, ItemEventType.CapacityChanged, occurredAt, actorGuid)
    {
        PreviousBand = previousBand;
        NewBand = newBand;

        usedMassUnit = MeasurementUnits.Of(usedMass.Unit).Type;
        usedMassValue = usedMass.Value;

        maxMassUnit = MeasurementUnits.Of(maxMass.Unit).Type;
        maxMassValue = maxMass.Value;
    }

    // Stock events: the owner is the container, which may not be loaded. They carry only what concerns the container:
    // no counterpart container and no item, which follow their own access rules.
#pragma warning disable CS8618 // Item stays unloaded when only the container guid is known.
    private ItemEvent(
        Guid containerGuid,
        Guid articleGuid,
        ItemEventType type,
        StockEffect effect,
        Scalar quantity,
        Guid? correlationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        EventType = EventType.Container;

        ItemGuid = containerGuid;

        ItemEventType = type;

        ArticleGuid = articleGuid;
        Quantity = quantity;
        StockEffect = effect;
        CorrelationGuid = correlationGuid;

        OccurredAt = occurredAt;
        ActorGuid = actorGuid;
    }
#pragma warning restore CS8618

    private static ItemEvent NewStock(
        Article article,
        Item container,
        ItemEventType type,
        StockEffect effect,
        Scalar quantity,
        Guid? correlationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        ArgumentNullException.ThrowIfNull(container);

        ThrowIfInvalidStock(article, container, quantity);

        return new ItemEvent(container.Guid, article.Guid, type, effect, quantity, correlationGuid, occurredAt, actorGuid)
        {
            Item = container,
        };
    }

    // An entity item counts as one unit of its article. The container is the item's parent, which the item already
    // guarantees is a container, so only its guid is needed.
    private static ItemEvent NewItemStock(
        Item item,
        Guid containerGuid,
        ItemEventType type,
        StockEffect effect,
        Guid correlationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new ItemEvent(
            containerGuid, item.ArticleGuid, type, effect, Scalar.FromAmount(1), correlationGuid, occurredAt, actorGuid);
    }

    private static void ThrowIfInvalidStock(Article article, Item container, Scalar quantity)
    {
        if (article.TrackingMode != ArticleTrackingMode.Event)
        {
            throw new FargoCoreException(
                $"A stock event cannot be recorded for article '{article.Guid}' because it is not event-tracked.",
                FargoErrorType.InvalidOperation);
        }

        if (quantity.Amount <= 0)
        {
            throw new FargoCoreException(
                "The quantity of a stock event must be strictly positive.",
                FargoErrorType.InvalidOperation);
        }

        if (container.Article.ArticleType != ArticleType.Container)
        {
            throw new FargoCoreException(
                $"Item '{container.Guid}' is not a container item.",
                FargoErrorType.InvalidOperation);
        }
    }

    /// <summary>
    /// Records <paramref name="quantity"/> of event-tracked stock entering <paramref name="container"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked or is inactive, the quantity is not strictly positive, or the item is not a
    /// container.
    /// </exception>
    public static ItemEvent NewStockAddedEvent(
        Article article,
        Item container,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        article.ThrowIfInactive("to record new stock");

        return NewStock(article, container, ItemEventType.StockAdded, Events.StockEffect.Increase, quantity, null, occurredAt, actorGuid);
    }

    /// <summary>
    /// Records <paramref name="quantity"/> of event-tracked stock leaving <paramref name="container"/> for good.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked, the quantity is not strictly positive, or the item is not a container.
    /// </exception>
    public static ItemEvent NewStockRemovedEvent(
        Article article,
        Item container,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid)
        => NewStock(article, container, ItemEventType.StockRemoved, Events.StockEffect.Decrease, quantity, null, occurredAt, actorGuid);

    /// <summary>
    /// Records <paramref name="quantity"/> of event-tracked stock lost in <paramref name="container"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked, the quantity is not strictly positive, or the item is not a container.
    /// </exception>
    public static ItemEvent NewStockLostEvent(
        Article article,
        Item container,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid)
        => NewStock(article, container, ItemEventType.StockLost, Events.StockEffect.Decrease, quantity, null, occurredAt, actorGuid);

    /// <summary>
    /// Records <paramref name="quantity"/> of lost event-tracked stock found in <paramref name="container"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked or is inactive, the quantity is not strictly positive, or the item is not a
    /// container.
    /// </exception>
    public static ItemEvent NewStockFoundEvent(
        Article article,
        Item container,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        article.ThrowIfInactive("to record found stock");

        return NewStock(article, container, ItemEventType.StockFound, Events.StockEffect.Increase, quantity, null, occurredAt, actorGuid);
    }

    /// <summary>
    /// Records <paramref name="quantity"/> of event-tracked stock consumed as a kit component, leaving
    /// <paramref name="container"/>. Pass the same <paramref name="correlationGuid"/> to every event of the assembly.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked, the quantity is not strictly positive, or the item is not a container.
    /// </exception>
    public static ItemEvent NewStockConsumedEvent(
        Article article,
        Item container,
        Scalar quantity,
        Guid correlationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
        => NewStock(article, container, ItemEventType.StockConsumed, Events.StockEffect.Decrease, quantity, correlationGuid, occurredAt, actorGuid);

    /// <summary>
    /// Records <paramref name="quantity"/> of event-tracked stock produced in <paramref name="container"/> by assembling
    /// a kit, or restored by disassembling one. Pass the same <paramref name="correlationGuid"/> to every event of the
    /// operation.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked or is inactive, the quantity is not strictly positive, or the item is not a
    /// container.
    /// </exception>
    public static ItemEvent NewStockProducedEvent(
        Article article,
        Item container,
        Scalar quantity,
        Guid correlationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        article.ThrowIfInactive("to produce stock");

        return NewStock(article, container, ItemEventType.StockProduced, Events.StockEffect.Increase, quantity, correlationGuid, occurredAt, actorGuid);
    }

    /// <summary>
    /// Records a move of event-tracked stock as the two events it is made of: one owned by the origin and one by the
    /// destination. Both share the instant and the correlation, so save them together.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked, the quantity is not strictly positive, origin and destination are the same
    /// container, or one of them is not a container.
    /// </exception>
    public static (ItemEvent Origin, ItemEvent Destination) NewStockMovedEvents(
        Article article,
        Item fromContainer,
        Item toContainer,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        ArgumentNullException.ThrowIfNull(fromContainer);

        ArgumentNullException.ThrowIfNull(toContainer);

        if (fromContainer.Guid == toContainer.Guid)
        {
            throw new FargoCoreException(
                $"A stock move cannot have the same origin and destination container '{fromContainer.Guid}'.",
                FargoErrorType.InvalidOperation);
        }

        ThrowIfInvalidStock(article, fromContainer, quantity);

        ThrowIfInvalidStock(article, toContainer, quantity);

        var correlationGuid = Guid.NewGuid();

        var movedTo = new ItemEvent(
            fromContainer.Guid, article.Guid, ItemEventType.StockMovedTo, Events.StockEffect.Decrease, quantity,
            correlationGuid, occurredAt, actorGuid)
        {
            Item = fromContainer,
        };

        var movedFrom = new ItemEvent(
            toContainer.Guid, article.Guid, ItemEventType.StockMovedFrom, Events.StockEffect.Increase, quantity,
            correlationGuid, occurredAt, actorGuid)
        {
            Item = toContainer,
        };

        return (movedTo, movedFrom);
    }

    /// <summary>
    /// Records an entity item entering <paramref name="containerGuid"/> as one unit of its article: created there, or
    /// placed there from loose. The item's own event carries the same <paramref name="correlationGuid"/>.
    /// </summary>
    public static ItemEvent NewItemStockAddedEvent(
        Item item, Guid containerGuid, Guid correlationGuid, DateTimeOffset occurredAt, Guid actorGuid)
        => NewItemStock(item, containerGuid, ItemEventType.StockAdded, Events.StockEffect.Increase, correlationGuid, occurredAt, actorGuid);

    /// <summary>
    /// Records an entity item leaving <paramref name="containerGuid"/> as one unit of its article: deleted there, or
    /// taken out to loose. The event stays after the item is deleted.
    /// </summary>
    public static ItemEvent NewItemStockRemovedEvent(
        Item item, Guid containerGuid, Guid correlationGuid, DateTimeOffset occurredAt, Guid actorGuid)
        => NewItemStock(item, containerGuid, ItemEventType.StockRemoved, Events.StockEffect.Decrease, correlationGuid, occurredAt, actorGuid);

    public static ItemEvent NewItemStockLostEvent(
        Item item, Guid containerGuid, Guid correlationGuid, DateTimeOffset occurredAt, Guid actorGuid)
        => NewItemStock(item, containerGuid, ItemEventType.StockLost, Events.StockEffect.Decrease, correlationGuid, occurredAt, actorGuid);

    public static ItemEvent NewItemStockFoundEvent(
        Item item, Guid containerGuid, Guid correlationGuid, DateTimeOffset occurredAt, Guid actorGuid)
        => NewItemStock(item, containerGuid, ItemEventType.StockFound, Events.StockEffect.Increase, correlationGuid, occurredAt, actorGuid);

    public static ItemEvent NewItemStockConsumedEvent(
        Item item, Guid containerGuid, Guid correlationGuid, DateTimeOffset occurredAt, Guid actorGuid)
        => NewItemStock(item, containerGuid, ItemEventType.StockConsumed, Events.StockEffect.Decrease, correlationGuid, occurredAt, actorGuid);

    public static ItemEvent NewItemStockProducedEvent(
        Item item, Guid containerGuid, Guid correlationGuid, DateTimeOffset occurredAt, Guid actorGuid)
        => NewItemStock(item, containerGuid, ItemEventType.StockProduced, Events.StockEffect.Increase, correlationGuid, occurredAt, actorGuid);

    /// <summary>
    /// Records an entity item moving between two containers as the events of each container. They and the item's own
    /// moved event share <paramref name="correlationGuid"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">Origin and destination are the same container.</exception>
    public static (ItemEvent Origin, ItemEvent Destination) NewItemStockMovedEvents(
        Item item,
        Guid fromContainerGuid,
        Guid toContainerGuid,
        Guid correlationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        if (fromContainerGuid == toContainerGuid)
        {
            throw new FargoCoreException(
                $"A stock move cannot have the same origin and destination container '{fromContainerGuid}'.",
                FargoErrorType.InvalidOperation);
        }

        return (
            NewItemStock(item, fromContainerGuid, ItemEventType.StockMovedTo, Events.StockEffect.Decrease, correlationGuid, occurredAt, actorGuid),
            NewItemStock(item, toContainerGuid, ItemEventType.StockMovedFrom, Events.StockEffect.Increase, correlationGuid, occurredAt, actorGuid));
    }

    /// <summary>
    /// The container events of an entity item that changed container: a move between two containers, an addition
    /// when it was loose, a removal when it is loose now, and nothing when it had and has none.
    /// </summary>
    public static IReadOnlyList<ItemEvent> NewItemStockRelocatedEvents(
        Item item,
        Guid? fromContainerGuid,
        Guid? toContainerGuid,
        Guid correlationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        if (fromContainerGuid == toContainerGuid)
        {
            return [];
        }

        if (fromContainerGuid is { } from && toContainerGuid is { } to)
        {
            var (origin, destination) = NewItemStockMovedEvents(item, from, to, correlationGuid, occurredAt, actorGuid);

            return [origin, destination];
        }

        return toContainerGuid is { } added
            ? [NewItemStockAddedEvent(item, added, correlationGuid, occurredAt, actorGuid)]
            : [NewItemStockRemovedEvent(item, fromContainerGuid!.Value, correlationGuid, occurredAt, actorGuid)];
    }

    /// <summary>
    /// Records the net stock of <paramref name="articleGuid"/> in <paramref name="containerGuid"/> that replaced its
    /// older stock events when event retention compacted them. A positive net enters the container. A negative net,
    /// which means the stock was already inconsistent, leaves it, so the sum of the events stays exact.
    /// </summary>
    /// <remarks>
    /// Dated at the cutoff of the compaction and caused by the system actor.
    /// </remarks>
    /// <exception cref="FargoCoreException">The net is zero or not a finite number.</exception>
    public static ItemEvent NewStockOpeningBalanceEvent(
        Guid articleGuid,
        Guid containerGuid,
        double net,
        DateTimeOffset compactedThrough)
    {
        if (net == 0 || !double.IsFinite(net))
        {
            throw new FargoCoreException(
                "An opening balance needs a non-zero, finite net quantity.",
                FargoErrorType.InvalidOperation);
        }

        return new ItemEvent(
            containerGuid,
            articleGuid,
            ItemEventType.StockOpeningBalance,
            net > 0 ? Events.StockEffect.Increase : Events.StockEffect.Decrease,
            Scalar.FromAmount(Math.Abs(net)),
            null,
            compactedThrough,
            FargoCoreWellKnowGuids.SystemActorGuid);
    }

    /// <exception cref="ArgumentException">The bands are the same.</exception>
    /// <exception cref="Common.FargoCoreException">A mass is not in one of the defined mass units.</exception>
    public static ItemEvent NewCapacityChangedEvent(
        Item container,
        CapacityBand previousBand,
        CapacityBand newBand,
        Mass usedMass,
        Mass maxMass,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        if (previousBand == newBand)
        {
            throw new ArgumentException("A capacity event needs a band change.", nameof(newBand));
        }

        return new(container, previousBand, newBand, usedMass, maxMass, occurredAt, actorGuid);
    }

    public static ItemEvent NewPartitionsChangedEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid)
        => new(item, ItemEventType.PartitionsChanged, occurredAt, actorGuid);

    /// <summary>
    /// Records that <paramref name="item"/> was fixed in place. The item keeps its container and position.
    /// </summary>
    /// <remarks>
    /// Call it after the item is fixed.
    /// </remarks>
    public static ItemEvent NewFixedEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid)
        => new(item, ItemEventType.Fixed, occurredAt, actorGuid);

    /// <summary>
    /// Records that <paramref name="item"/> was released. The item keeps its container and position.
    /// </summary>
    /// <remarks>
    /// Call it after the item is unfixed.
    /// </remarks>
    public static ItemEvent NewUnfixedEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid)
        => new(item, ItemEventType.Unfixed, occurredAt, actorGuid);

    /// <summary>
    /// Records the creation of <paramref name="item"/>, inside its parent container if it has one.
    /// </summary>
    /// <remarks>
    /// Call it after the item is placed in its first container.
    /// </remarks>
    public static ItemEvent NewCreatedEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid, Guid? correlationGuid = null)
        => new(item, ItemEventType.Created, occurredAt, actorGuid)
        {
            CorrelationGuid = correlationGuid,
            ToItemContainerGuid = item.ParentItemContainerGuid,
        };

    /// <summary>
    /// Records that <paramref name="item"/> moved from <paramref name="fromContainerGuid"/> to its current parent
    /// container, or out of all containers.
    /// </summary>
    /// <remarks>
    /// Call it after the item is moved, with the parent it had before.
    /// </remarks>
    public static ItemEvent NewMovedEvent(Item item, Guid? fromContainerGuid, DateTimeOffset occurredAt, Guid actorGuid, Guid? correlationGuid = null)
        => new(item, ItemEventType.Moved, occurredAt, actorGuid)
        {
            CorrelationGuid = correlationGuid,
            FromItemContainerGuid = fromContainerGuid,
            ToItemContainerGuid = item.ParentItemContainerGuid,
        };

    /// <summary>
    /// Records that <paramref name="item"/> was lost in its container. The item keeps the container.
    /// </summary>
    /// <remarks>
    /// Call it after the item is marked lost.
    /// </remarks>
    public static ItemEvent NewLostEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid, Guid? correlationGuid = null)
        => new(item, ItemEventType.Lost, occurredAt, actorGuid)
        {
            CorrelationGuid = correlationGuid,
            FromItemContainerGuid = item.ParentItemContainerGuid,
        };

    /// <summary>
    /// Records that the lost <paramref name="item"/> was found, entering its parent container if it has one.
    /// </summary>
    /// <remarks>
    /// Call it after the item is marked found and placed.
    /// </remarks>
    public static ItemEvent NewFoundEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid, Guid? correlationGuid = null)
        => new(item, ItemEventType.Found, occurredAt, actorGuid)
        {
            CorrelationGuid = correlationGuid,
            ToItemContainerGuid = item.ParentItemContainerGuid,
        };

    /// <summary>
    /// Records that <paramref name="item"/> reached the end of its shelf life. The item stays where it is.
    /// </summary>
    /// <remarks>
    /// Caused by the system actor, because the maintenance service finds the expired items. <paramref name="whileLost"/>
    /// and <paramref name="insideLostContainer"/> record the item's stock state at the time, so the notices can say so.
    /// </remarks>
    public static ItemEvent NewExpiredEvent(Item item, DateTimeOffset occurredAt, bool whileLost, bool insideLostContainer)
        => new(item, ItemEventType.Expired, occurredAt, FargoCoreWellKnowGuids.SystemActorGuid)
        {
            ExpiredWhileLost = whileLost,
            ExpiredInsideLostContainer = insideLostContainer,
        };

    /// <summary>
    /// Records that <paramref name="item"/> was consumed as a kit component, leaving <paramref name="fromContainerGuid"/>
    /// for the kit item.
    /// </summary>
    /// <remarks>
    /// Call it after the item is consumed into the kit.
    /// </remarks>
    public static ItemEvent NewConsumedEvent(Item item, Guid? fromContainerGuid, DateTimeOffset occurredAt, Guid actorGuid, Guid? correlationGuid = null)
        => new(item, ItemEventType.Consumed, occurredAt, actorGuid)
        {
            CorrelationGuid = correlationGuid,
            FromItemContainerGuid = fromContainerGuid,
        };

    /// <summary>
    /// Records that the consumed <paramref name="item"/> was restored into its parent container when its kit was
    /// disassembled.
    /// </summary>
    /// <remarks>
    /// Call it after the item is restored and placed.
    /// </remarks>
    public static ItemEvent NewRestoredEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid, Guid? correlationGuid = null)
        => new(item, ItemEventType.Restored, occurredAt, actorGuid)
        {
            CorrelationGuid = correlationGuid,
            ToItemContainerGuid = item.ParentItemContainerGuid,
        };
}

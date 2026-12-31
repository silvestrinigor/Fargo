using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using UnitsNet;

namespace Fargo.Core.Events;

/// <summary>
/// A change to the own stock of a container: the stock directly inside it, nested containers not included. It belongs
/// to the container, which has no item of its own for event-tracked stock. Entity items also record their stock here,
/// for history only. Append-only: deleting the container deletes its stock events.
/// </summary>
/// <remarks>
/// <para>
/// Seeing the stock events of a container needs access to the container.
/// </para>
/// <para>
/// A stock move is two events, one owned by the origin container and one by the destination, with the same
/// <see cref="CorrelationGuid"/>. A stock event carries only what concerns its container: no counterpart container and
/// no item, which follow their own access rules.
/// </para>
/// </remarks>
public class StockEvent : Event
{
    /// <summary>
    /// The container whose own stock changed. For an entity item's stock event, the container is the item's parent, not
    /// the item itself.
    /// </summary>
    public Guid ContainerGuid { get; private init; }

    public Item Container { get; private init; }

    public Guid ArticleGuid { get; private init; }

    public StockEventType StockEventType { get; private init; }

    /// <summary>
    /// The quantity that changed. Always strictly positive: whether it adds or takes away is <see cref="StockEffect"/>.
    /// One for an entity item.
    /// </summary>
    public Scalar Quantity { get; private init; }

    /// <summary>
    /// Whether the event increased or decreased the own stock of the container that owns it, nested containers not
    /// included.
    /// </summary>
    public StockEffect StockEffect { get; private init; }

    /// <summary>
    /// Groups the events of one operation: the two halves of a stock move, or the events of one kit assembly, or an
    /// entity item's own event and its container events. It is not unique. <see langword="null"/> when the event
    /// stands alone.
    /// </summary>
    public Guid? CorrelationGuid { get; private init; }

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    // Required by EF Core.
    private StockEvent() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

    // The owner is the container, which may not be loaded. Stock events carry only what concerns the container: no
    // counterpart container and no item, which follow their own access rules.
#pragma warning disable CS8618 // Container stays unloaded when only the container guid is known.
    private StockEvent(
        Guid containerGuid,
        Guid articleGuid,
        StockEventType type,
        StockEffect effect,
        Scalar quantity,
        Guid? correlationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        EventType = EventType.Stock;

        ContainerGuid = containerGuid;

        StockEventType = type;

        ArticleGuid = articleGuid;
        Quantity = quantity;
        StockEffect = effect;
        CorrelationGuid = correlationGuid;

        OccurredAt = occurredAt;
        ActorGuid = actorGuid;
    }
#pragma warning restore CS8618

    private static StockEvent NewStock(
        Article article,
        Item container,
        StockEventType type,
        StockEffect effect,
        Scalar quantity,
        Guid? correlationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        ArgumentNullException.ThrowIfNull(container);

        ThrowIfInvalidStock(article, container, quantity);

        return new StockEvent(container.Guid, article.Guid, type, effect, quantity, correlationGuid, occurredAt, actorGuid)
        {
            Container = container,
        };
    }

    // An entity item counts as one unit of its article. The container is the item's parent, which the item already
    // guarantees is a container, so only its guid is needed.
    private static StockEvent NewItemStock(
        Item item,
        Guid containerGuid,
        StockEventType type,
        StockEffect effect,
        Guid correlationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new StockEvent(
            containerGuid, item.ArticleGuid, type, effect, Scalar.FromAmount(1), correlationGuid, occurredAt, actorGuid);
    }

    private static void ThrowIfInvalidStock(Article article, Item container, Scalar quantity)
    {
        if (article.TrackingMode != ArticleTrackingMode.Event)
        {
            throw new FargoCoreException(
                FargoErrorCodes.StockArticleNotEventTracked,
                $"A stock event cannot be recorded for article '{article.Guid}' because it is not event-tracked.",
                FargoErrorType.InvalidOperation);
        }

        if (quantity.Amount <= 0)
        {
            throw new FargoCoreException(
                FargoErrorCodes.StockQuantityNotPositive,
                "The quantity of a stock event must be strictly positive.",
                FargoErrorType.InvalidOperation);
        }

        if (container.Article.ArticleType != ArticleType.Container)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ItemNotAContainer,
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
    public static StockEvent NewStockAddedEvent(
        Article article,
        Item container,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid)
        => NewStockAddedEvent(article, container, quantity, occurredAt, actorGuid, null);

    /// <summary>
    /// Records <paramref name="quantity"/> of event-tracked stock entering <paramref name="container"/>, grouped with
    /// the other events of the same operation by <paramref name="correlationGuid"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked or is inactive, the quantity is not strictly positive, or the item is not a
    /// container.
    /// </exception>
    public static StockEvent NewStockAddedEvent(
        Article article,
        Item container,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid,
        Guid? correlationGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        article.ThrowIfInactive("to record new stock");

        return NewStock(article, container, StockEventType.StockAdded, Events.StockEffect.Increase, quantity, correlationGuid, occurredAt, actorGuid);
    }

    /// <summary>
    /// Records <paramref name="quantity"/> of event-tracked stock leaving <paramref name="container"/> for good.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked, the quantity is not strictly positive, or the item is not a container.
    /// </exception>
    public static StockEvent NewStockRemovedEvent(
        Article article,
        Item container,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid)
        => NewStock(article, container, StockEventType.StockRemoved, Events.StockEffect.Decrease, quantity, null, occurredAt, actorGuid);

    /// <summary>
    /// Records <paramref name="quantity"/> of event-tracked stock lost in <paramref name="container"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked, the quantity is not strictly positive, or the item is not a container.
    /// </exception>
    public static StockEvent NewStockLostEvent(
        Article article,
        Item container,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid)
        => NewStock(article, container, StockEventType.StockLost, Events.StockEffect.Decrease, quantity, null, occurredAt, actorGuid);

    /// <summary>
    /// Records <paramref name="quantity"/> of lost event-tracked stock found in <paramref name="container"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked or is inactive, the quantity is not strictly positive, or the item is not a
    /// container.
    /// </exception>
    public static StockEvent NewStockFoundEvent(
        Article article,
        Item container,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        article.ThrowIfInactive("to record found stock");

        return NewStock(article, container, StockEventType.StockFound, Events.StockEffect.Increase, quantity, null, occurredAt, actorGuid);
    }

    /// <summary>
    /// Records <paramref name="quantity"/> of event-tracked stock consumed as a kit component, leaving
    /// <paramref name="container"/>. Pass the same <paramref name="correlationGuid"/> to every event of the assembly.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked, the quantity is not strictly positive, or the item is not a container.
    /// </exception>
    public static StockEvent NewStockConsumedEvent(
        Article article,
        Item container,
        Scalar quantity,
        Guid correlationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
        => NewStock(article, container, StockEventType.StockConsumed, Events.StockEffect.Decrease, quantity, correlationGuid, occurredAt, actorGuid);

    /// <summary>
    /// Records <paramref name="quantity"/> of event-tracked stock produced in <paramref name="container"/> by assembling
    /// a kit, or restored by disassembling one. Pass the same <paramref name="correlationGuid"/> to every event of the
    /// operation.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked or is inactive, the quantity is not strictly positive, or the item is not a
    /// container.
    /// </exception>
    public static StockEvent NewStockProducedEvent(
        Article article,
        Item container,
        Scalar quantity,
        Guid correlationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        article.ThrowIfInactive("to produce stock");

        return NewStock(article, container, StockEventType.StockProduced, Events.StockEffect.Increase, quantity, correlationGuid, occurredAt, actorGuid);
    }

    /// <summary>
    /// Records a move of event-tracked stock as the two events it is made of: one owned by the origin and one by the
    /// destination. Both share the instant and the correlation, so save them together.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked, the quantity is not strictly positive, origin and destination are the same
    /// container, or one of them is not a container.
    /// </exception>
    public static (StockEvent Origin, StockEvent Destination) NewStockMovedEvents(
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
                FargoErrorCodes.StockSameContainer,
                $"A stock move cannot have the same origin and destination container '{fromContainer.Guid}'.",
                FargoErrorType.InvalidOperation);
        }

        ThrowIfInvalidStock(article, fromContainer, quantity);

        ThrowIfInvalidStock(article, toContainer, quantity);

        var correlationGuid = Guid.NewGuid();

        var movedTo = new StockEvent(
            fromContainer.Guid, article.Guid, StockEventType.StockMovedTo, Events.StockEffect.Decrease, quantity,
            correlationGuid, occurredAt, actorGuid)
        {
            Container = fromContainer,
        };

        var movedFrom = new StockEvent(
            toContainer.Guid, article.Guid, StockEventType.StockMovedFrom, Events.StockEffect.Increase, quantity,
            correlationGuid, occurredAt, actorGuid)
        {
            Container = toContainer,
        };

        return (movedTo, movedFrom);
    }

    /// <summary>
    /// Records an entity item entering <paramref name="containerGuid"/> as one unit of its article: created there, or
    /// placed there from loose. The item's own event carries the same <paramref name="correlationGuid"/>.
    /// </summary>
    public static StockEvent NewItemStockAddedEvent(
        Item item, Guid containerGuid, Guid correlationGuid, DateTimeOffset occurredAt, Guid actorGuid)
        => NewItemStock(item, containerGuid, StockEventType.StockAdded, Events.StockEffect.Increase, correlationGuid, occurredAt, actorGuid);

    /// <summary>
    /// Records an entity item leaving <paramref name="containerGuid"/> as one unit of its article: deleted there, or
    /// taken out to loose. The event stays after the item is deleted.
    /// </summary>
    public static StockEvent NewItemStockRemovedEvent(
        Item item, Guid containerGuid, Guid correlationGuid, DateTimeOffset occurredAt, Guid actorGuid)
        => NewItemStock(item, containerGuid, StockEventType.StockRemoved, Events.StockEffect.Decrease, correlationGuid, occurredAt, actorGuid);

    public static StockEvent NewItemStockLostEvent(
        Item item, Guid containerGuid, Guid correlationGuid, DateTimeOffset occurredAt, Guid actorGuid)
        => NewItemStock(item, containerGuid, StockEventType.StockLost, Events.StockEffect.Decrease, correlationGuid, occurredAt, actorGuid);

    public static StockEvent NewItemStockFoundEvent(
        Item item, Guid containerGuid, Guid correlationGuid, DateTimeOffset occurredAt, Guid actorGuid)
        => NewItemStock(item, containerGuid, StockEventType.StockFound, Events.StockEffect.Increase, correlationGuid, occurredAt, actorGuid);

    public static StockEvent NewItemStockConsumedEvent(
        Item item, Guid containerGuid, Guid correlationGuid, DateTimeOffset occurredAt, Guid actorGuid)
        => NewItemStock(item, containerGuid, StockEventType.StockConsumed, Events.StockEffect.Decrease, correlationGuid, occurredAt, actorGuid);

    public static StockEvent NewItemStockProducedEvent(
        Item item, Guid containerGuid, Guid correlationGuid, DateTimeOffset occurredAt, Guid actorGuid)
        => NewItemStock(item, containerGuid, StockEventType.StockProduced, Events.StockEffect.Increase, correlationGuid, occurredAt, actorGuid);

    /// <summary>
    /// Records an entity item moving between two containers as the events of each container. They and the item's own
    /// moved event share <paramref name="correlationGuid"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">Origin and destination are the same container.</exception>
    public static (StockEvent Origin, StockEvent Destination) NewItemStockMovedEvents(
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
                FargoErrorCodes.StockSameContainer,
                $"A stock move cannot have the same origin and destination container '{fromContainerGuid}'.",
                FargoErrorType.InvalidOperation);
        }

        return (
            NewItemStock(item, fromContainerGuid, StockEventType.StockMovedTo, Events.StockEffect.Decrease, correlationGuid, occurredAt, actorGuid),
            NewItemStock(item, toContainerGuid, StockEventType.StockMovedFrom, Events.StockEffect.Increase, correlationGuid, occurredAt, actorGuid));
    }

    /// <summary>
    /// The container events of an entity item that changed container: a move between two containers, an addition
    /// when it was loose, a removal when it is loose now, and nothing when it had and has none.
    /// </summary>
    public static IReadOnlyList<StockEvent> NewItemStockRelocatedEvents(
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
    public static StockEvent NewStockOpeningBalanceEvent(
        Guid articleGuid,
        Guid containerGuid,
        double net,
        DateTimeOffset compactedThrough)
    {
        if (net == 0 || !double.IsFinite(net))
        {
            throw new FargoCoreException(
                FargoErrorCodes.StockOpeningBalanceInvalid,
                "An opening balance needs a non-zero, finite net quantity.",
                FargoErrorType.InvalidOperation);
        }

        return new StockEvent(
            containerGuid,
            articleGuid,
            StockEventType.StockOpeningBalance,
            net > 0 ? Events.StockEffect.Increase : Events.StockEffect.Decrease,
            Scalar.FromAmount(Math.Abs(net)),
            null,
            compactedThrough,
            FargoCoreWellKnowGuids.SystemActorGuid);
    }
}

using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using UnitsNet;

namespace Fargo.Core.Events;

/// <summary>
/// A quantity of an article that entered stock, left stock, or moved between containers, always
/// stored as a movement from an origin to a destination.
/// </summary>
/// <remarks>
/// <para>
/// Event-tracked articles have no per-unit <see cref="Item"/>, so clients record their stock with
/// the factories on this type and <see cref="ItemGuid"/> is <see langword="null"/>. Event-tracked stock
/// always lives inside a container: a creation needs a destination, a deletion needs an origin, and a
/// movement needs both. Taking stock out of every container is a deletion.
/// </para>
/// <para>
/// For entity-tracked articles the application records an event when an <see cref="Item"/> is
/// created, moved or deleted, with the item factories on this type. An item may exist outside any
/// container, so for those events a missing origin or destination is allowed. Deleting a container deletes
/// the items inside it, so each of them gets its own deletion event.
/// </para>
/// <para>
/// The container guids are plain values, not foreign keys, so an event keeps naming a container after
/// that container is deleted.
/// </para>
/// <para>
/// Events recorded before event-tracked stock was required to be in a container can have no origin or
/// destination where the rule now requires one. They are kept as history.
/// </para>
/// </remarks>
public class ArticleItemEvent : Event
{
    public Guid ArticleGuid { get; private init; }

    public Article Article { get; private init; }

    public ArticleItemEventType ArticleItemEventType { get; private init; }

    /// <summary>
    /// <see langword="null"/> for an event-tracked article. Not a foreign key, so the event stays after the item is deleted.
    /// </summary>
    public Guid? ItemGuid { get; private init; }

    /// <summary>
    /// Always strictly positive; direction comes from origin and destination, not from the sign. A
    /// <see cref="Scalar"/>, so fractional and bulk amounts are allowed. It is 1 for an item event.
    /// </summary>
    public Scalar Quantity { get; private init; }

    /// <summary>
    /// <see langword="null"/> when the event has no origin (a creation, or an item that was loose).
    /// </summary>
    public Guid? FromItemContainerGuid { get; private init; }

    /// <summary>
    /// <see langword="null"/> when the event has no destination (a deletion, or an item that is loose).
    /// </summary>
    public Guid? ToItemContainerGuid { get; private init; }

    /// <summary>
    /// For the creation of an item, the production date given with it. <see langword="null"/> when none was given, and for
    /// every other event.
    /// </summary>
    public DateTimeOffset? ProducedAt { get; private init; }

    /// <summary>
    /// The <see cref="Entities.Assemblies.Assembly"/> this event belongs to, when it was recorded by an assembly or a
    /// disassembly. <see langword="null"/> for every other event. It groups the events of one operation.
    /// </summary>
    public Guid? OperationGuid { get; private init; }

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    // Required by EF Core.
    private ArticleItemEvent() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

    private ArticleItemEvent(
        Article article,
        ArticleItemEventType eventType,
        Scalar quantity,
        Item? fromContainer,
        Item? toContainer,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        if (article.TrackingMode != ArticleTrackingMode.Event)
        {
            throw new FargoCoreException(
                $"An item event cannot be recorded for article '{article.Guid}' because it is not event-tracked.",
                FargoErrorType.InvalidOperation);
        }

        if (quantity.Amount <= 0)
        {
            throw new FargoCoreException(
                "The quantity of an item event must be strictly positive.",
                FargoErrorType.InvalidOperation);
        }

        ThrowIfNotContainer(fromContainer);

        ThrowIfNotContainer(toContainer);

        EventType = EventType.Item;

        ArticleGuid = article.Guid;
        Article = article;

        ArticleItemEventType = eventType;

        Quantity = quantity;

        FromItemContainerGuid = fromContainer?.Guid;

        ToItemContainerGuid = toContainer?.Guid;

        OccurredAt = occurredAt;
        ActorGuid = actorGuid;
    }

    // For an item, and for an opening balance: the article is not loaded, only its identifier is needed.
    private ArticleItemEvent(
        Guid? itemGuid,
        Guid articleGuid,
        ArticleItemEventType eventType,
        Scalar quantity,
        Guid? fromContainerGuid,
        Guid? toContainerGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid,
        DateTimeOffset? producedAt = null)
    {
        EventType = EventType.Item;

        ArticleGuid = articleGuid;

        ProducedAt = producedAt;

        ArticleItemEventType = eventType;

        ItemGuid = itemGuid;

        OccurredAt = occurredAt;
        ActorGuid = actorGuid;

        Quantity = quantity;

        FromItemContainerGuid = fromContainerGuid;

        ToItemContainerGuid = toContainerGuid;
    }

    /// <summary>
    /// Records a movement of <paramref name="quantity"/> of event-tracked stock from one container to another.
    /// <paramref name="occurredAt"/> is the application clock, or the back-dated instant of an import.
    /// </summary>
    /// <remarks>
    /// Event-tracked stock is always inside a container, so both containers are required. Use
    /// <see cref="NewRemovedEvent"/> to take stock out of a container for good.
    /// </remarks>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked, the quantity is not strictly positive, origin and destination are the same
    /// container, or a container is not a container-type article.
    /// </exception>
    public static ArticleItemEvent NewMovedEvent(
        Article article,
        Item fromContainer,
        Item toContainer,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(fromContainer);

        ArgumentNullException.ThrowIfNull(toContainer);

        if (fromContainer.Guid == toContainer.Guid)
        {
            throw new FargoCoreException(
                $"A movement event cannot have the same origin and destination container '{fromContainer.Guid}'.",
                FargoErrorType.InvalidOperation);
        }

        return new ArticleItemEvent(
            article,
            ArticleItemEventType.Moved,
            quantity,
            fromContainer,
            toContainer,
            occurredAt,
            actorGuid);
    }

    /// <summary>
    /// Records the creation of <paramref name="quantity"/> of event-tracked stock inside a container.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked or is inactive, the quantity is not strictly positive, or the container is not
    /// a container-type article.
    /// </exception>
    public static ArticleItemEvent NewAddedEvent(
        Article article,
        Item container,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        ArgumentNullException.ThrowIfNull(container);

        article.ThrowIfInactive("to record new stock");

        return new(
            article,
            ArticleItemEventType.Added,
            quantity,
            fromContainer: null,
            toContainer: container,
            occurredAt,
            actorGuid);
    }

    /// <summary>
    /// Records the deletion of <paramref name="quantity"/> of event-tracked stock from a container. The stock is
    /// out of the system afterwards.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked, the quantity is not strictly positive, or the container is not
    /// a container-type article.
    /// </exception>
    public static ArticleItemEvent NewRemovedEvent(
        Article article,
        Item container,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(container);

        return new(
            article,
            ArticleItemEventType.Removed,
            quantity,
            fromContainer: container,
            toContainer: null,
            occurredAt,
            actorGuid);
    }

    /// <summary>
    /// Records that <paramref name="quantity"/> of event-tracked stock was lost in a container. Like a deletion the stock
    /// leaves the container, but it can come back with <see cref="NewFoundEvent"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked, the quantity is not strictly positive, or the container is not a container-type
    /// article.
    /// </exception>
    public static ArticleItemEvent NewLostEvent(
        Article article,
        Item container,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(container);

        return new(
            article,
            ArticleItemEventType.Lost,
            quantity,
            fromContainer: container,
            toContainer: null,
            occurredAt,
            actorGuid);
    }

    /// <summary>
    /// Records that <paramref name="quantity"/> of lost event-tracked stock was found, in a container.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked or is inactive, the quantity is not strictly positive, or the container is
    /// not a container-type article.
    /// </exception>
    public static ArticleItemEvent NewFoundEvent(
        Article article,
        Item container,
        Scalar quantity,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        ArgumentNullException.ThrowIfNull(container);

        article.ThrowIfInactive("to record found stock");

        return new(
            article,
            ArticleItemEventType.Found,
            quantity,
            fromContainer: null,
            toContainer: container,
            occurredAt,
            actorGuid);
    }

    /// <summary>
    /// Records the creation of <paramref name="item"/>, inside its parent container if it has one.
    /// </summary>
    /// <remarks>
    /// Call it after the item is placed in its first container.
    /// </remarks>
    public static ArticleItemEvent NewItemCreatedEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new ArticleItemEvent(
            item.Guid,
            item.ArticleGuid,
            ArticleItemEventType.Added,
            Scalar.FromAmount(1),
            fromContainerGuid: null,
            toContainerGuid: item.ParentItemContainerGuid,
            occurredAt,
            actorGuid,
            item.ProducedAt);
    }

    /// <summary>
    /// Records that <paramref name="item"/> moved from <paramref name="fromContainerGuid"/> to its
    /// current parent container, or out of all containers.
    /// </summary>
    /// <remarks>
    /// Call it after the item is moved, with the parent it had before.
    /// </remarks>
    public static ArticleItemEvent NewItemMovedEvent(Item item, Guid? fromContainerGuid, DateTimeOffset occurredAt, Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new ArticleItemEvent(
            item.Guid,
            item.ArticleGuid,
            ArticleItemEventType.Moved,
            Scalar.FromAmount(1),
            fromContainerGuid,
            toContainerGuid: item.ParentItemContainerGuid,
            occurredAt,
            actorGuid);
    }

    /// <summary>
    /// Records that <paramref name="item"/> was lost in its container. The item keeps the container; the event marks
    /// that the quantity left active stock.
    /// </summary>
    /// <remarks>
    /// Call it after the item is marked lost.
    /// </remarks>
    public static ArticleItemEvent NewItemLostEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new ArticleItemEvent(
            item.Guid,
            item.ArticleGuid,
            ArticleItemEventType.Lost,
            Scalar.FromAmount(1),
            fromContainerGuid: item.ParentItemContainerGuid,
            toContainerGuid: null,
            occurredAt,
            actorGuid);
    }

    /// <summary>
    /// Records that the lost <paramref name="item"/> was found, entering its parent container if it has one.
    /// </summary>
    /// <remarks>
    /// Call it after the item is marked found and placed.
    /// </remarks>
    public static ArticleItemEvent NewItemFoundEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new ArticleItemEvent(
            item.Guid,
            item.ArticleGuid,
            ArticleItemEventType.Found,
            Scalar.FromAmount(1),
            fromContainerGuid: null,
            toContainerGuid: item.ParentItemContainerGuid,
            occurredAt,
            actorGuid);
    }

    /// <summary>
    /// Records the deletion of <paramref name="item"/> from its parent container, if it has one.
    /// </summary>
    public static ArticleItemEvent NewItemDeletedEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new ArticleItemEvent(
            item.Guid,
            item.ArticleGuid,
            ArticleItemEventType.Removed,
            Scalar.FromAmount(1),
            fromContainerGuid: item.ParentItemContainerGuid,
            toContainerGuid: null,
            occurredAt,
            actorGuid);
    }

    /// <summary>
    /// Records the deletion of an item that was inside a container that is deleted with it, from the parent it had.
    /// </summary>
    public static ArticleItemEvent NewContainedItemDeletedEvent(
        Guid itemGuid,
        Guid articleGuid,
        Guid parentContainerGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
        => new(
            itemGuid,
            articleGuid,
            ArticleItemEventType.Removed,
            Scalar.FromAmount(1),
            fromContainerGuid: parentContainerGuid,
            toContainerGuid: null,
            occurredAt,
            actorGuid);

    /// <summary>
    /// Records the net stock of <paramref name="containerGuid"/> that replaced the older events of the article when
    /// event retention compacted them. A positive net enters the container; a negative net, which means the stock was
    /// already inconsistent, leaves it, so the sum of the events stays exact.
    /// </summary>
    /// <remarks>
    /// It is dated at the cutoff of the compaction and caused by the system actor. The compaction it belongs to is the
    /// <see cref="ArticleItemEventCompaction"/> of the article.
    /// </remarks>
    /// <exception cref="FargoCoreException">The net is zero or not a finite number.</exception>
    public static ArticleItemEvent NewOpeningBalanceEvent(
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

        return new ArticleItemEvent(
            itemGuid: null,
            articleGuid,
            ArticleItemEventType.OpeningBalance,
            Scalar.FromAmount(Math.Abs(net)),
            fromContainerGuid: net < 0 ? containerGuid : null,
            toContainerGuid: net > 0 ? containerGuid : null,
            compactedThrough,
            FargoCoreWellKnowGuids.SystemActorGuid);
    }

    /// <summary>
    /// Records that <paramref name="quantity"/> of event-tracked stock was consumed as a kit component when a kit was
    /// assembled. Like a removal it leaves the container; it can come back when the kit is disassembled.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked, the quantity is not strictly positive, or the container is not a container-type
    /// article.
    /// </exception>
    public static ArticleItemEvent NewConsumedEvent(
        Article article,
        Item container,
        Scalar quantity,
        Guid operationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(container);

        return new ArticleItemEvent(article, ArticleItemEventType.Consumed, quantity, fromContainer: container, toContainer: null, occurredAt, actorGuid)
        {
            OperationGuid = operationGuid,
        };
    }

    /// <summary>
    /// Records that <paramref name="quantity"/> of event-tracked stock was produced in a container by assembling a kit,
    /// or restored by disassembling one. Like an addition it enters the container.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not event-tracked or is inactive, the quantity is not strictly positive, or the container is not a
    /// container-type article.
    /// </exception>
    public static ArticleItemEvent NewProducedEvent(
        Article article,
        Item container,
        Scalar quantity,
        Guid operationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        ArgumentNullException.ThrowIfNull(container);

        article.ThrowIfInactive("to produce stock");

        return new ArticleItemEvent(article, ArticleItemEventType.Produced, quantity, fromContainer: null, toContainer: container, occurredAt, actorGuid)
        {
            OperationGuid = operationGuid,
        };
    }

    /// <summary>
    /// Records that <paramref name="item"/> was consumed as a kit component, leaving <paramref name="fromContainerGuid"/>
    /// for the kit item.
    /// </summary>
    public static ArticleItemEvent NewItemConsumedEvent(
        Item item,
        Guid? fromContainerGuid,
        Guid operationGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new ArticleItemEvent(
            item.Guid,
            item.ArticleGuid,
            ArticleItemEventType.Consumed,
            Scalar.FromAmount(1),
            fromContainerGuid,
            toContainerGuid: null,
            occurredAt,
            actorGuid)
        {
            OperationGuid = operationGuid,
        };
    }

    /// <summary>
    /// Records that <paramref name="item"/> was produced by an assembly, or restored by a disassembly, entering its
    /// current parent container.
    /// </summary>
    /// <remarks>
    /// Call it after the item is created and placed (a produced kit), or restored into its destination (a component).
    /// </remarks>
    public static ArticleItemEvent NewItemProducedEvent(Item item, Guid operationGuid, DateTimeOffset occurredAt, Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new ArticleItemEvent(
            item.Guid,
            item.ArticleGuid,
            ArticleItemEventType.Produced,
            Scalar.FromAmount(1),
            fromContainerGuid: null,
            toContainerGuid: item.ParentItemContainerGuid,
            occurredAt,
            actorGuid)
        {
            OperationGuid = operationGuid,
        };
    }

    private static void ThrowIfNotContainer(Item? container)
    {
        if (container is not null && container.Article.ArticleType != ArticleType.Container)
        {
            throw new FargoCoreException(
                $"Item '{container.Guid}' is not a container item.",
                FargoErrorType.InvalidOperation);
        }
    }
}

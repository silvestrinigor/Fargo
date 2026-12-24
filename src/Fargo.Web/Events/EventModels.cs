using Fargo.Web.Common;

namespace Fargo.Web.Events;

/// <summary>
/// The kinds of event the system records, one per event source. <see cref="Item"/> and <see cref="Stock"/> are
/// read with the same permission but shown apart.
/// </summary>
public enum EventKind
{
    Article,
    Item,
    Stock,
    Partition,
    User,
    UserGroup,
    ServiceAccount
}

/// <summary>
/// One event ready to show: what happened (the kind and the kind's own type), to which entity (resolved to a name
/// and a link), when and by whom.
/// </summary>
/// <param name="EventType">The kind's own event type number, worded by that kind's labels.</param>
/// <param name="Entity">The entity the event happened to, resolved to a name or a restricted placeholder.</param>
/// <param name="EntityHref">The page of the entity, or <see langword="null"/> when it has none or is restricted.</param>
/// <param name="Article">
/// The stocked article of a stock event, resolved to a name; <see langword="null"/> for other kinds.
/// </param>
/// <param name="Actor">
/// Who caused the event, resolved to a name. The system actor is recognised without a lookup.
/// </param>
/// <param name="CorrelationGuid">Set when the event is part of a larger operation; drives "Related events".</param>
public sealed record EventRow(
    Guid Guid,
    EventKind Kind,
    int EventType,
    Guid EntityGuid,
    ResolvedName Entity,
    string? EntityHref,
    ResolvedName? Article,
    Guid? ArticleGuid,
    string? ArticleHref,
    Guid ActorGuid,
    ResolvedName Actor,
    DateTimeOffset? OccurredAt,
    Guid? CorrelationGuid);

/// <summary>One page of events, newest first, with the total count and whether older ones remain.</summary>
public sealed record EventPage(IReadOnlyList<EventRow> Rows, int TotalCount, bool HasNextPage)
{
    public static readonly EventPage Empty = new([], 0, false);
}

/// <summary>An entity chosen in the Events entity picker, to filter the timeline to its events.</summary>
public sealed record EntitySelection(Guid Guid, EntityKind Kind, string Name);

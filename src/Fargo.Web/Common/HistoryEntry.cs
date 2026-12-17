namespace Fargo.Web.Common;

/// <summary>
/// One event in an entity's history, normalized from the per-entity event DTOs so one component can show them all.
/// </summary>
/// <param name="EventType">The numeric event type; worded by each entity's label helper.</param>
/// <param name="ActorGuid">The actor that caused the event, or <see langword="null"/> when the API did not give one.</param>
public sealed record HistoryEntry(Guid Guid, int EventType, DateTimeOffset? OccurredAt, Guid? ActorGuid);

/// <summary>
/// One page of history entries, newest first, with whether older ones remain.
/// </summary>
public sealed record HistoryPage(IReadOnlyList<HistoryEntry> Entries, bool HasNextPage)
{
    public static readonly HistoryPage Empty = new([], false);
}

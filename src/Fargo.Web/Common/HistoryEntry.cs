namespace Fargo.Web.Common;

/// <summary>
/// One event in an entity's history, normalized from the per-entity event DTOs so one component can show them all.
/// </summary>
/// <param name="EventType">The numeric event type; worded by each entity's label helper.</param>
/// <param name="ActorGuid">The actor that caused the event, or <see langword="null"/> when the API did not give one.</param>
public sealed record HistoryEntry(Guid Guid, int EventType, DateTimeOffset? OccurredAt, Guid? ActorGuid);

/// <summary>
/// One page of history entries, newest first, with the total number of events and whether older ones remain.
/// </summary>
public sealed record HistoryPage(IReadOnlyList<HistoryEntry> Entries, int TotalCount, bool HasNextPage)
{
    public static readonly HistoryPage Empty = new([], 0, false);
}

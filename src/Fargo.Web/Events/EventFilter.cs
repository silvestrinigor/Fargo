using Fargo.Web.Common;
using System.Globalization;

namespace Fargo.Web.Events;

/// <summary>
/// The filters applied in the Events explorer. Empty means no restriction: every kind the user may read, across
/// every partition they can access.
/// </summary>
/// <param name="Kinds">The event kinds to list; empty lists every readable kind.</param>
/// <param name="EventType">The kind's own event type number; only meaningful with exactly one kind.</param>
/// <param name="EntityGuid">The entity whose events to list, or <see langword="null"/> for every entity.</param>
/// <param name="EntityKind">The kind of the chosen entity, when known, so its icon and the kind list can adapt.</param>
/// <param name="From">The inclusive start of the period, in UTC.</param>
/// <param name="To">The inclusive end of the period, in UTC.</param>
/// <param name="CorrelationGuid">The operation whose events to list; applies to item and stock events only.</param>
public sealed record EventFilter(
    IReadOnlyList<EventKind> Kinds,
    int? EventType = null,
    Guid? EntityGuid = null,
    EntityKind? EntityKind = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    Guid? CorrelationGuid = null)
{
    public static readonly EventFilter Empty = new([]);

    public bool HasAny
        => Kinds.Count > 0 || EventType.HasValue || EntityGuid.HasValue
        || From.HasValue || To.HasValue || CorrelationGuid.HasValue;

    /// <summary>
    /// Reads a filter from the URL query parameters, ignoring any value that does not parse so a hand-edited URL
    /// never throws.
    /// </summary>
    public static EventFilter FromQuery(
        string? kinds, int? type, Guid? entity, string? from, string? to, Guid? correlation)
    {
        List<EventKind> parsedKinds = [];

        foreach (var token in (kinds ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Enum.TryParse<EventKind>(token, ignoreCase: true, out var kind) && !parsedKinds.Contains(kind))
            {
                parsedKinds.Add(kind);
            }
        }

        return new EventFilter(
            parsedKinds,
            type,
            entity,
            EntityKind: null,
            From: ParseInstant(from),
            To: ParseInstant(to),
            CorrelationGuid: correlation);
    }

    /// <summary>The query-parameter values for this filter, with null for any part that is not set.</summary>
    public IReadOnlyDictionary<string, object?> ToQuery() => new Dictionary<string, object?>
    {
        ["kinds"] = Kinds.Count > 0 ? string.Join(',', Kinds) : null,
        // The event type only makes sense with a single kind, so it is dropped otherwise.
        ["type"] = Kinds.Count == 1 ? EventType : null,
        ["entity"] = EntityGuid,
        ["from"] = From?.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
        ["to"] = To?.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
        ["correlation"] = CorrelationGuid,
    };

    private static DateTimeOffset? ParseInstant(string? value)
        => DateTimeOffset.TryParse(
            value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed)
            ? parsed
            : null;
}

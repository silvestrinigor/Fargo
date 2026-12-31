using System.Globalization;

namespace Fargo.Web.Audit;

/// <summary>
/// The filters applied in the Audit explorer. Empty means no restriction: every audit log of every actor the user
/// can access, newest first.
/// </summary>
/// <param name="ActorGuid">The actor whose commands to list, or <see langword="null"/> for every actor.</param>
/// <param name="ActorType">The actor-type code (API <c>ActorType</c>): 1 user, 2 service, 3 system.</param>
/// <param name="AuditLogType">The audit-log-type code (one per audited command), from the metadata catalog.</param>
/// <param name="SourceType">The source-type code (how the command arrived), from the metadata catalog.</param>
/// <param name="From">The inclusive start of the period, in UTC.</param>
/// <param name="To">The inclusive end of the period, in UTC.</param>
public sealed record AuditFilter(
    Guid? ActorGuid = null,
    int? ActorType = null,
    int? AuditLogType = null,
    int? SourceType = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null)
{
    public static readonly AuditFilter Empty = new();

    public bool HasAny
        => ActorGuid.HasValue || ActorType.HasValue || AuditLogType.HasValue
        || SourceType.HasValue || From.HasValue || To.HasValue;

    /// <summary>
    /// Reads a filter from the URL query parameters, ignoring any value that does not parse so a hand-edited URL
    /// never throws.
    /// </summary>
    public static AuditFilter FromQuery(
        Guid? actor, int? actorType, int? type, int? source, string? from, string? to)
        => new(actor, actorType, type, source, ParseInstant(from), ParseInstant(to));

    /// <summary>The query-parameter values for this filter, with null for any part that is not set.</summary>
    public IReadOnlyDictionary<string, object?> ToQuery() => new Dictionary<string, object?>
    {
        ["actor"] = ActorGuid,
        ["actorType"] = ActorType,
        ["type"] = AuditLogType,
        ["source"] = SourceType,
        ["from"] = From?.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
        ["to"] = To?.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
    };

    private static DateTimeOffset? ParseInstant(string? value)
        => DateTimeOffset.TryParse(
            value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed)
            ? parsed
            : null;
}

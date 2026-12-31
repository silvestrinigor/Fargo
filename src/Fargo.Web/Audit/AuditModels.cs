using Fargo.Web.Common;

namespace Fargo.Web.Audit;

/// <summary>
/// One audit log ready to show: the command it recorded (worded from the metadata catalog), who ran it, where it
/// came from, when, and the full metadata the command captured.
/// </summary>
/// <param name="AuditLogType">The audit-log-type code; <see cref="TypeLabel"/> is its worded form.</param>
/// <param name="SourceType">The source-type code; <see cref="SourceLabel"/> is its worded form.</param>
/// <param name="Actor">The actor that ran the command, resolved to a name, or the system actor.</param>
/// <param name="Metadata">Every field the command captured, as key/value pairs, ordered by key.</param>
public sealed record AuditRow(
    Guid Guid,
    int AuditLogType,
    string TypeLabel,
    int SourceType,
    string SourceLabel,
    Guid ActorGuid,
    ResolvedName Actor,
    string? IpAddress,
    DateTimeOffset? OccurredAt,
    IReadOnlyList<AuditMetadataEntry> Metadata);

/// <summary>One captured field of an audit log: its name and its value, both already turned into text.</summary>
public sealed record AuditMetadataEntry(string Key, string Value);

/// <summary>An actor chosen in the Audit filter, to list only its commands.</summary>
public sealed record AuditActorChoice(Guid Guid, string Name);

/// <summary>One page of audit logs, newest first, with the total count and whether older ones remain.</summary>
public sealed record AuditPage(IReadOnlyList<AuditRow> Rows, int TotalCount, bool HasNextPage)
{
    public static readonly AuditPage Empty = new([], 0, false);
}

using Fargo.Client.ErrorHandling;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Microsoft.Kiota.Abstractions.Serialization;
using System.Globalization;

namespace Fargo.Web.Audit;

/// <summary>
/// Lists the audit logs for the Audit explorer, hiding the generated client types. Each log records one audited
/// command: the command (worded through <see cref="AuditCatalog"/>), the actor that ran it, its source, the instant
/// and the metadata the command captured. The actor name is read through the shared name cache. API errors
/// propagate as <see cref="FargoApiException"/>.
/// </summary>
public sealed class AuditService(CurrentUserApi api, NameResolver nameResolver, AuditCatalog catalog)
{
    public async Task<AuditPage> ListAsync(
        AuditFilter filter, string? sort, int page, int limit, CancellationToken cancellationToken = default)
    {
        await catalog.EnsureLoadedAsync(cancellationToken);

        var client = await api.GetClientAsync();

        var result = await client.V1.AuditLogs.GetAsync(request =>
        {
            request.QueryParameters.ActorGuid = filter.ActorGuid;
            request.QueryParameters.ActorType = filter.ActorType;
            request.QueryParameters.AuditLogType = filter.AuditLogType;
            request.QueryParameters.SourceType = filter.SourceType;
            request.QueryParameters.PeriodStart = filter.From;
            request.QueryParameters.PeriodEnd = filter.To;
            request.QueryParameters.Sort = string.IsNullOrWhiteSpace(sort) ? "-occurredat" : sort;
            request.QueryParameters.Page = page;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        var dtos = (result?.Items ?? [])
            .Where(e => e.Guid.HasValue && e.ActorGuid.HasValue)
            .ToList();

        var actorNames = await nameResolver.ActorsAsync(
            dtos.Select(e => e.ActorGuid!.Value).Where(g => g != WellKnownActors.System), cancellationToken);

        var rows = dtos.Select(e =>
        {
            var actorGuid = e.ActorGuid!.Value;
            var actor = actorNames.TryGetValue(actorGuid, out var name) ? name : ResolvedName.Restricted;
            var type = e.AuditLogType ?? 0;
            var source = e.SourceType ?? 0;

            return new AuditRow(
                e.Guid!.Value,
                type,
                catalog.TypeName(type),
                source,
                catalog.SourceName(source),
                actorGuid,
                actor,
                e.IpAddress,
                e.OccurredAt,
                ReadMetadata(e.Metadata));
        }).ToList();

        return new AuditPage(rows, result?.TotalCount ?? rows.Count, result?.HasNextPage ?? false);
    }

    private static IReadOnlyList<AuditMetadataEntry> ReadMetadata(Fargo.Client.Models.AuditLogDto_metadata? metadata)
    {
        if (metadata?.AdditionalData is not { Count: > 0 } data)
        {
            return [];
        }

        return [.. data
            .OrderBy(pair => pair.Key, StringComparer.CurrentCultureIgnoreCase)
            .Select(pair => new AuditMetadataEntry(pair.Key, Stringify(pair.Value)))];
    }

    // The metadata values arrive as Kiota untyped nodes (the schema is open); turn each into readable text.
    private static string Stringify(object? value) => value switch
    {
        null or UntypedNull => string.Empty,
        UntypedString s => s.GetValue() ?? string.Empty,
        UntypedBoolean b => b.GetValue().ToString(),
        UntypedInteger i => i.GetValue().ToString(CultureInfo.CurrentCulture),
        UntypedLong l => l.GetValue().ToString(CultureInfo.CurrentCulture),
        UntypedDecimal m => m.GetValue().ToString(CultureInfo.CurrentCulture),
        UntypedDouble d => d.GetValue().ToString(CultureInfo.CurrentCulture),
        UntypedFloat f => f.GetValue().ToString(CultureInfo.CurrentCulture),
        UntypedObject o => "{ " + string.Join(", ", o.GetValue().Select(kv => $"{kv.Key}: {Stringify(kv.Value)}")) + " }",
        UntypedArray a => "[" + string.Join(", ", a.GetValue().Select(Stringify)) + "]",
        string str => str,
        bool flag => flag.ToString(),
        _ => value.ToString() ?? string.Empty
    };
}

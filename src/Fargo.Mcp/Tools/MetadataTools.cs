using Fargo.Client;
using Fargo.Mcp.Authentication;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace Fargo.Mcp.Tools;

[McpServerToolType]
public static class MetadataTools
{
    private const string Catalogs =
        "entity-types, audit-log-types, action-types, actor-types, article-types, article-tracking-modes, "
        + "barcode-formats, item-event-types, supply-order-statuses, audit-source-types, article-event-types, user-event-types, user-group-event-types, service-account-event-types, partition-event-types, setting-keys, event-types, container-event-types, capacity-bands, error-types";

    [McpServerTool(Name = "fargo_metadata_get")]
    [Description("List the numeric codes (id) and names the API uses for an enumeration. Use it to translate codes such as entity types, audit log types or permissions.")]
    public static async Task<IReadOnlyList<CatalogEntrySummary>> GetCatalogAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The catalog to list. One of: " + Catalogs + ".")] string catalog,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var m = client.V1.Metadata;

        var entries = catalog.Trim().ToLowerInvariant() switch
        {
            "entity-types" => await m.EntityTypes.GetAsync(cancellationToken: cancellationToken),
            "audit-log-types" => await m.AuditLogTypes.GetAsync(cancellationToken: cancellationToken),
            "action-types" => await m.ActionTypes.GetAsync(cancellationToken: cancellationToken),
            "actor-types" => await m.ActorTypes.GetAsync(cancellationToken: cancellationToken),
            "article-types" => await m.ArticleTypes.GetAsync(cancellationToken: cancellationToken),
            "article-tracking-modes" => await m.ArticleTrackingModes.GetAsync(cancellationToken: cancellationToken),
            "barcode-formats" => await m.BarcodeFormats.GetAsync(cancellationToken: cancellationToken),
            "item-event-types" => await m.ItemEventTypes.GetAsync(cancellationToken: cancellationToken),
            "supply-order-statuses" => await m.SupplyOrderStatuses.GetAsync(cancellationToken: cancellationToken),
            "audit-source-types" => await m.AuditSourceTypes.GetAsync(cancellationToken: cancellationToken),
            "article-event-types" => await m.ArticleEventTypes.GetAsync(cancellationToken: cancellationToken),
            "user-event-types" => await m.UserEventTypes.GetAsync(cancellationToken: cancellationToken),
            "user-group-event-types" => await m.UserGroupEventTypes.GetAsync(cancellationToken: cancellationToken),
            "service-account-event-types" => await m.ServiceAccountEventTypes.GetAsync(cancellationToken: cancellationToken),
            "partition-event-types" => await m.PartitionEventTypes.GetAsync(cancellationToken: cancellationToken),
            "setting-keys" => await m.SettingKeys.GetAsync(cancellationToken: cancellationToken),
            "event-types" => await m.EventTypes.GetAsync(cancellationToken: cancellationToken),
            "container-event-types" => await m.ContainerEventTypes.GetAsync(cancellationToken: cancellationToken),
            "capacity-bands" => await m.CapacityBands.GetAsync(cancellationToken: cancellationToken),
            "error-types" => await m.ErrorTypes.GetAsync(cancellationToken: cancellationToken),
            _ => throw new ArgumentException($"Unknown catalog '{catalog}'. Use one of: {Catalogs}.", nameof(catalog)),
        };

        return entries?.Select(e => new CatalogEntrySummary(e.Id, e.Name)).ToArray() ?? [];
    }
}

public sealed record CatalogEntrySummary(int? Id, string? Name);

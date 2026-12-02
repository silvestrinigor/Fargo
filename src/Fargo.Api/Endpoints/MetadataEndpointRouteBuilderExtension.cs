using Fargo.Api.Versioning;
using Fargo.Application.Abstractions;
using Fargo.Application.Dtos.Metadata;
using Fargo.Application.Queries.Metadata;

namespace Fargo.Api.Endpoints;

public static class MetadataEndpointRouteBuilderExtension
{
    public static void MapFargoMetadata(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapMetadataGroup();

        group.MapCatalog("/entity-types", "GetEntityTypes", "Gets the entity types", MetadataCatalog.EntityTypes);
        group.MapCatalog("/audit-log-types", "GetAuditLogTypes", "Gets the audit log types", MetadataCatalog.AuditLogTypes);
        group.MapCatalog("/action-types", "GetActionTypes", "Gets the action (permission) types", MetadataCatalog.ActionTypes);
        group.MapCatalog("/actor-types", "GetActorTypes", "Gets the actor types", MetadataCatalog.ActorTypes);
        group.MapCatalog("/article-types", "GetArticleTypes", "Gets the article types", MetadataCatalog.ArticleTypes);
        group.MapCatalog("/article-tracking-modes", "GetArticleTrackingModes", "Gets the article tracking modes", MetadataCatalog.ArticleTrackingModes);
        group.MapCatalog("/barcode-formats", "GetBarcodeFormats", "Gets the barcode formats", MetadataCatalog.BarcodeFormats);
        group.MapCatalog("/item-event-types", "GetItemEventTypes", "Gets the item event types", MetadataCatalog.ItemEventTypes);
        group.MapCatalog("/supply-order-statuses", "GetSupplyOrderStatuses", "Gets the supply order statuses", MetadataCatalog.SupplyOrderStatuses);
        group.MapCatalog("/audit-source-types", "GetAuditSourceTypes", "Gets the audit source types", MetadataCatalog.AuditSourceTypes);
        group.MapCatalog("/article-event-types", "GetArticleEventTypes", "Gets the article event types", MetadataCatalog.ArticleEventTypes);
        group.MapCatalog("/user-event-types", "GetUserEventTypes", "Gets the user event types", MetadataCatalog.UserEventTypes);
        group.MapCatalog("/user-group-event-types", "GetUserGroupEventTypes", "Gets the user group event types", MetadataCatalog.UserGroupEventTypes);
        group.MapCatalog("/service-account-event-types", "GetServiceAccountEventTypes", "Gets the service account event types", MetadataCatalog.ServiceAccountEventTypes);
        group.MapCatalog("/partition-event-types", "GetPartitionEventTypes", "Gets the partition event types", MetadataCatalog.PartitionEventTypes);
        group.MapCatalog("/setting-keys", "GetSettingKeys", "Gets the setting keys", MetadataCatalog.SettingKeys);
        group.MapCatalog("/event-types", "GetEventTypes", "Gets the event types, the scopes of an event retention", MetadataCatalog.EventTypes);
group.MapCatalog("/container-event-types", "GetContainerEventTypes", "Gets the container event types", MetadataCatalog.ContainerEventTypes);
group.MapCatalog("/capacity-bands", "GetCapacityBands", "Gets the capacity bands of a container", MetadataCatalog.CapacityBands);
        group.MapCatalog("/error-types", "GetErrorTypes", "Gets the error types", MetadataCatalog.ErrorTypes);
        group.MapUnits("/mass-units", "GetMassUnits", "Gets the mass units", MeasurementKind.Mass);
        group.MapUnits("/length-units", "GetLengthUnits", "Gets the length units", MeasurementKind.Length);
group.MapUnits("/area-units", "GetAreaUnits", "Gets the area units", MeasurementKind.Area);
    }

    private static void MapUnits(
        this IEndpointRouteBuilder builder,
        string pattern,
        string name,
        string summary,
        MeasurementKind kind)
    {
        builder
        .MapGet(pattern, async (
            IQueryHandler<MeasurementUnitsQuery, IReadOnlyList<MeasurementUnitDto>> handler,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await handler.HandleAsync(new MeasurementUnitsQuery(kind), cancellationToken)))
        .WithName(name)
        .WithSummary(summary)
        .WithDescription($"{summary} as abbreviation and name pairs. A measurement's unit is given and returned as the abbreviation, in any case on input and in this spelling on output; no other unit is accepted.")
        .Produces<IReadOnlyList<MeasurementUnitDto>>(StatusCodes.Status200OK);
    }

    private static RouteGroupBuilder MapMetadataGroup(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("Metadata", "/metadata")
        .RequireAuthorization()
        .WithTags("Metadata")
        .RequireRateLimiting("general-authenticated");

        return group;
    }

    private static void MapCatalog(
        this IEndpointRouteBuilder builder,
        string pattern,
        string name,
        string summary,
        MetadataCatalog catalog)
    {
        builder
        .MapGet(pattern, async (
            IQueryHandler<CatalogQuery, IReadOnlyList<CatalogEntryDto>> handler,
            CancellationToken cancellationToken) =>
        {
            var response = await handler.HandleAsync(new CatalogQuery(catalog), cancellationToken);

            return TypedResults.Ok(response);
        })
        .WithName(name)
        .WithSummary(summary)
        .WithDescription($"{summary} as id and name pairs. The id is the numeric code the API accepts and returns; the values are fixed by the application and are not read from the database.")
        .Produces<IReadOnlyList<CatalogEntryDto>>(StatusCodes.Status200OK);
    }
}

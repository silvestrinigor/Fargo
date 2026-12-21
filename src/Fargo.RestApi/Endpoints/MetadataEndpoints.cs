using Fargo.Application.Abstractions;
using Fargo.Application.Dtos.Metadata;
using Fargo.Application.Queries.Metadata;
using Fargo.RestApi.Versioning;

namespace Fargo.RestApi.Endpoints;

public static class MetadataEndpoints
{
    public static void MapMetadataEndpoints(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapAuthenticatedGroup("Metadata", "/metadata");

        group.MapCatalog("/entity-types", "GetEntityTypes", "Gets the entity types", MetadataCatalog.EntityTypes);

        group.MapCatalog("/audit-log-types", "GetAuditLogTypes", "Gets the audit log types", MetadataCatalog.AuditLogTypes);

        group.MapCatalog("/action-types", "GetActionTypes", "Gets the action (permission) types", MetadataCatalog.ActionTypes);

        group.MapCatalog("/actor-types", "GetActorTypes", "Gets the actor types", MetadataCatalog.ActorTypes);

        group.MapCatalog("/article-types", "GetArticleTypes", "Gets the article types", MetadataCatalog.ArticleTypes);

        group.MapCatalog("/article-tracking-modes", "GetArticleTrackingModes", "Gets the article tracking modes", MetadataCatalog.ArticleTrackingModes);

        group.MapCatalog("/supply-order-statuses", "GetSupplyOrderStatuses", "Gets the supply order statuses", MetadataCatalog.SupplyOrderStatuses);

        group.MapCatalog("/audit-source-types", "GetAuditSourceTypes", "Gets the audit source types", MetadataCatalog.AuditSourceTypes);

        group.MapCatalog("/article-event-types", "GetArticleEventTypes", "Gets the article event types", MetadataCatalog.ArticleEventTypes);

        group.MapCatalog("/user-event-types", "GetUserEventTypes", "Gets the user event types", MetadataCatalog.UserEventTypes);

        group.MapCatalog("/user-group-event-types", "GetUserGroupEventTypes", "Gets the user group event types", MetadataCatalog.UserGroupEventTypes);

        group.MapCatalog("/service-account-event-types", "GetServiceAccountEventTypes", "Gets the service account event types", MetadataCatalog.ServiceAccountEventTypes);

        group.MapCatalog("/partition-event-types", "GetPartitionEventTypes", "Gets the partition event types", MetadataCatalog.PartitionEventTypes);

        group.MapCatalog("/setting-keys", "GetSettingKeys", "Gets the setting keys", MetadataCatalog.SettingKeys);

        group.MapCatalog("/event-types", "GetEventTypes", "Gets the event types, the scopes of an event retention", MetadataCatalog.EventTypes);

        group.MapCatalog("/item-event-types", "GetItemEventTypes", "Gets the container event types", MetadataCatalog.ItemEventTypes);

        group.MapCatalog("/stock-event-types", "GetStockEventTypes", "Gets the stock event types", MetadataCatalog.StockEventTypes);

        group.MapCatalog("/capacity-bands", "GetCapacityBands", "Gets the capacity bands of a container", MetadataCatalog.CapacityBands);

        group.MapCatalog("/error-types", "GetErrorTypes", "Gets the error types", MetadataCatalog.ErrorTypes);

        group.MapGet("/error-codes", async (
                IQueryHandler<ErrorCodesQuery, IReadOnlyList<ErrorCodeDto>> handler,
                CancellationToken cancellationToken) =>
            TypedResults.Ok(await handler.HandleAsync(new ErrorCodesQuery(), cancellationToken)))
            .WithName("GetErrorCodes")
            .WithSummary("Gets the error codes")
            .WithDescription("Lists the codes the API reports in the errorCode extension of an error response, with what each means and the names of the values it reports in the parameters extension. Codes are stable: a client words an error by its code and falls back to the errorType and the status for a code it does not know.")
            .Produces<IReadOnlyList<ErrorCodeDto>>(StatusCodes.Status200OK);

        group.MapUnits("/mass-units", "GetMassUnits", "Gets the mass units", MeasurementKind.Mass);

        group.MapUnits("/length-units", "GetLengthUnits", "Gets the length units", MeasurementKind.Length);

        group.MapUnits("/volume-units", "GetVolumeUnits", "Gets the volume units", MeasurementKind.Volume);
    }

    private static void MapUnits(
        this IEndpointRouteBuilder builder,
        string pattern,
        string name,
        string summary,
        MeasurementKind kind)
    {
        builder.MapGet(pattern, async (
            IQueryHandler<MeasurementUnitsQuery, IReadOnlyList<MeasurementUnitDto>> handler,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await handler.HandleAsync(new MeasurementUnitsQuery(kind), cancellationToken)))
            .WithName(name)
            .WithSummary(summary)
            .WithDescription($"{summary} as abbreviation and name pairs. A measurement's unit is given and returned as the abbreviation, in any case on input and in this spelling on output; no other unit is accepted.")
            .Produces<IReadOnlyList<MeasurementUnitDto>>(StatusCodes.Status200OK);
    }

    private static void MapCatalog(
        this IEndpointRouteBuilder builder,
        string pattern,
        string name,
        string summary,
        MetadataCatalog catalog)
    {
        builder.MapGet(pattern, async (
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

using Fargo.Application.Abstractions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Containers;
using Fargo.Application.Queries.Containers;
using Fargo.Core.Events;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

/// <remarks>
/// The history of items. The stock of containers is a separate resource, under /stock-events.
/// </remarks>
public static class ItemEventEndpoints
{
    public static void MapItemEventEndpoints(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapAuthenticatedGroup("ItemEvents", "/item-events");

        group.MapGet("/", GetManyItemEventsAsync)
            .WithName("GetItemEvents")
            .WithSummary("Gets item events")
            .WithDescription("Retrieves a paginated list of the events of every item the caller can access, optionally filtered by item, correlation, event type, actor, and time period, oldest first by default, including the total number of matching entries. "
                + "Item history: a created, moved, lost, found, consumed or restored event records the item entering or leaving a container: fromItemContainerGuid is the container it left and toItemContainerGuid the one it entered, null when it was or is loose. An expired event is recorded by the maintenance service when the shelf life of the item ends, with the system actor and no containers. A fixed or unfixed event records the item being fixed in place or released. A partitions changed event is recorded when the partitions of an item change. "
                + "A capacity changed event is recorded when the mass inside a container, nested containers included, moves it into another capacity band against its maximum mass: none (below 50%), half (50%), high (80%), critical (90%), reached (100%) or exceeded (above 100%). A higher band is recorded at once; a lower one only when the mass is 2 percentage points below the threshold of the band. It carries the previous and the new band, the used mass and the maximum mass, with the system actor. "
                + "An entity item's own event and the stock events of its containers from the same operation share a correlationGuid: filter by it, and read the stock events under /stock-events. "
                + "Use sort to order the list: occurredat, itemeventtype or itemguid, prefixed with - for descending. Events belong to their item and are deleted with it. Requires the ReadItemEvents permission.")
            .Produces<PagedResult<ItemEventDto>>(StatusCodes.Status200OK);
    }

    private static async Task<Ok<PagedResult<ItemEventDto>>> GetManyItemEventsAsync(
        Page? page,
        Limit? limit,
        Guid? itemGuid,
        Guid? correlationGuid,
        ItemEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<ItemEventsQuery, PagedResult<ItemEventDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new ItemEventsQuery(
            withPagination, itemGuid, eventType, actorGuid, periodStart, periodEnd, sort, correlationGuid);

        return TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
    }
}

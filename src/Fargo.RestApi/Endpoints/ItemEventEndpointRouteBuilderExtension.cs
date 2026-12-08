using Fargo.RestApi.Versioning;
using Fargo.Application.Abstractions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Containers;
using Fargo.Application.Queries.Containers;
using Fargo.Core.Events;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

/// <remarks>
/// The history of what happened to entity-tracked items: created, moved, lost, found and expired, the changes of
/// partitions, and the changes of capacity band of container items. It belongs to the item and is deleted with it, so
/// there is no deletion event; the stock ledger of the article keeps that one.
/// </remarks>
public static class ItemEventEndpointRouteBuilderExtension
{
    public static void MapFargoItemEvent(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("ItemEvents", "/item-events")
        .RequireAuthorization()
        .WithTags("ItemEvents")
        .RequireRateLimiting("general-authenticated");

        group
        .MapGet("/", GetManyItemEventsAsync)
        .WithName("GetItemEvents")
        .WithSummary("Gets item events")
        .WithDescription("Retrieves a paginated list of item events of every item the caller can access, optionally filtered by item, event type, actor, and time period, oldest first by default, including the total number of matching entries. A created, moved, lost or found event records the item entering or leaving a container: fromItemContainerGuid is the container it left and toItemContainerGuid the one it entered, null when it was or is loose. Each of them is recorded together with the matching event of the article in /article-item-events. An expired event is recorded by the maintenance service when the shelf life of the item ends, dated at that instant, with the system actor and no containers. A capacity changed event is recorded when the mass inside a container, nested containers included, moves it into another capacity band against its maximum mass: none (below 50%), half (50%), high (80%), critical (90%), reached (100%) or exceeded (above 100%). A higher band is recorded at once; a lower one only when the mass is 2 percentage points below the threshold of the band, so a container near a threshold does not report every time it crosses. A container without a maximum mass records no capacity events. A capacity event carries the previous and the new band, the used mass and the maximum mass; the maintenance service records it, so the actor is the system actor. A partitions changed event is recorded when the partitions of an item change, and carries no band or mass; its actor is the one that changed them. Use sort to order the list: occurredat, itemeventtype or itemguid, prefixed with - for descending. Item events belong to their item and are deleted with it, so there is no deletion event: the removed event of the article records it. Requires the ReadItemEvents permission.")
        .Produces<PagedResult<ItemEventDto>>(StatusCodes.Status200OK);
    }

    private static async Task<Ok<PagedResult<ItemEventDto>>> GetManyItemEventsAsync(
        Page? page,
        Limit? limit,
        Guid? itemGuid,
        ItemEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<ItemEventsQuery, PagedResult<ItemEventDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new ItemEventsQuery(withPagination, itemGuid, eventType, actorGuid, periodStart, periodEnd, sort);

        return TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
    }
}

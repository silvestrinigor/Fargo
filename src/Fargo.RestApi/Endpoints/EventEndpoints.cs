using Fargo.Application.Abstractions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Events;
using Fargo.Application.Queries.Events;
using Fargo.Core.Events;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

/// <remarks>
/// One timeline across every kind of event. Each kind keeps its own endpoint for the kind-specific details; this
/// one lists what happened, to what, when and by whom, for browsing and linking to an entity.
/// </remarks>
public static class EventEndpoints
{
    public static void MapEventEndpoints(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapAuthenticatedGroup("Events", "/events");

        group.MapGet("/", GetManyEventsAsync)
            .WithName("GetEvents")
            .WithSummary("Gets events of every kind")
            .WithDescription("Retrieves one paginated list of events across every kind, oldest first by default, including the total number of matching entries. "
                + "Pass kinds to limit which kinds are listed (article, user, user group, service account, partition, container for item events, stock); omit it to list every kind the caller may read. A kind the caller has no permission to read is left out, so an actor that can read none gets an empty page. Each kind is access-filtered the way its own list is: article and partition events by partition access, item and stock events by container access, actor events by the actor's partitions. "
                + "Each entry holds the kind, the kind's own event type number (word it with that kind's metadata catalog), the entity the event happened to (entityGuid, the container for a stock event), the stocked article for a stock event, the actor, the instant and an optional correlation. Read the kind-specific details from that kind's endpoint, filtering by entityGuid. "
                + "Filter by entityGuid to one entity's events (for a stock event this matches the container or the article). Filter by correlationGuid to one operation, which only applies to item and stock events, so the other kinds are left out when it is set. eventType filters by the kind's own event type number and is only allowed with exactly one kind (400 otherwise). periodStart and periodEnd are inclusive. Use sort to order the list: occurredat or kind, prefixed with - for descending.")
            .Produces<PagedResult<EventSummaryDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);
    }

    private static async Task<Ok<PagedResult<EventSummaryDto>>> GetManyEventsAsync(
        Page? page,
        Limit? limit,
        EventType[]? kinds,
        int? eventType,
        Guid? entityGuid,
        Guid? correlationGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<EventsQuery, PagedResult<EventSummaryDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new EventsQuery(
            withPagination, kinds, eventType, periodStart, periodEnd, entityGuid, correlationGuid, sort);

        return TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
    }
}

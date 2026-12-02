using Fargo.Api.Versioning;
using Fargo.Application.Abstractions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Containers;
using Fargo.Application.Queries.Containers;
using Fargo.Core.Events;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.Api.Endpoints;

/// <remarks>
/// The history of what happened to container items: so far, the changes of capacity band. It belongs to the item and
/// is deleted with it, so there is no deletion event.
/// </remarks>
public static class ContainerEventEndpointRouteBuilderExtension
{
    public static void MapFargoContainerEvent(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("ContainerEvents", "/container-events")
        .RequireAuthorization()
        .WithTags("ContainerEvents")
        .RequireRateLimiting("general-authenticated");

        group
        .MapGet("/", GetManyContainerEventsAsync)
        .WithName("GetContainerEvents")
        .WithSummary("Gets container events")
        .WithDescription("Retrieves a paginated list of container events of every container item the caller can access, optionally filtered by container, event type, actor, and time period, oldest first by default, including the total number of matching entries. A capacity changed event is recorded when the mass inside a container, nested containers included, moves it into another capacity band against its maximum mass: none (below 50%), half (50%), high (80%), critical (90%), reached (100%) or exceeded (above 100%). A higher band is recorded at once; a lower one only when the mass is 2 percentage points below the threshold of the band, so a container near a threshold does not report every time it crosses. A container without a maximum mass records no events. The event carries the previous and the new band, the used mass and the maximum mass. Use sort to order the list: occurredat, containereventtype or containerguid, prefixed with - for descending. Container events belong to their container item and are deleted with it, so there is no deletion event. The maintenance service records them, so the actor is the system actor. Requires the ReadContainerEvents permission.")
        .Produces<PagedResult<ContainerEventDto>>(StatusCodes.Status200OK);
    }

    private static async Task<Ok<PagedResult<ContainerEventDto>>> GetManyContainerEventsAsync(
        Page? page,
        Limit? limit,
        Guid? containerGuid,
        ContainerEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<ContainerEventsQuery, PagedResult<ContainerEventDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new ContainerEventsQuery(withPagination, containerGuid, eventType, actorGuid, periodStart, periodEnd, sort);

        return TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
    }
}

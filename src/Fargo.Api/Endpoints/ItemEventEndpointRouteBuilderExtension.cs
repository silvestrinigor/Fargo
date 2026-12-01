using Fargo.Api.Versioning;
using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Idempotency;
using Fargo.Application.Queries.Items;
using Fargo.Core.Events;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Fargo.Api.Endpoints;

public static class ItemEventEndpointRouteBuilderExtension
{
    public static void MapFargoItemEvent(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapItemEventGroup();

        group.MapGetItemEvents();

        group.MapCreateItemEvent();
    }

    private static RouteGroupBuilder MapItemEventGroup(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("ItemEvents", "/item/events")
        .RequireAuthorization()
        .WithTags("ItemEvents")
        .RequireRateLimiting("general-authenticated");

        return group;
    }

    #region Get Many

    private static IEndpointRouteBuilder MapGetItemEvents(this IEndpointRouteBuilder builder)
    {
        builder
        .MapGet("/", GetManyItemEventsAsync)
        .WithName("GetItemEvents")
        .WithSummary("Gets multiple item events")
        .WithDescription("Retrieves a paginated list of item events, optionally filtered by article, event type, and time period, oldest first by default, including the total number of matching entries. Use sort to order the list: occurredat, itemeventtype or articleguid, prefixed with - for descending. Requires the ReadItemEvents permission; only events whose article is accessible to the caller are returned.")
        .Produces<PagedResult<ItemEventDto>>(StatusCodes.Status200OK);

        return builder;
    }

    private static async Task<Ok<PagedResult<ItemEventDto>>> GetManyItemEventsAsync(
        Page? page,
        Limit? limit,
        Guid? articleGuid,
        ItemEventType? eventType,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<ItemEventsQuery, PagedResult<ItemEventDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new ItemEventsQuery(withPagination, articleGuid, eventType, periodStart, periodEnd, sort);

        var response = await handler.HandleAsync(query, cancellationToken);

        return TypedResults.Ok(response);
    }

    #endregion Get Many

    #region Create event

    private static IEndpointRouteBuilder MapCreateItemEvent(this IEndpointRouteBuilder builder)
    {
        builder
        .MapPost("/", CreateItemEvent)
        .WithName("CreateItemEvent")
        .WithSummary("Records an item event")
        .WithDescription("Records a new item event for an event-tracked article. The eventType selects the kind: a movement of a quantity between containers, or the creation or deletion of a quantity of stock (optionally at a container). Event-based stock is not unit-tracked, so a single creation or deletion can cover many units. Returns the identifier of the recorded event. Only valid for articles whose tracking mode is Event. Send an Idempotency-Key header (a GUID) to make the request safe to retry: a retry with the same key returns the first result instead of recording the event again. Use a new key for a different request.")
        .Produces<Guid>(StatusCodes.Status200OK)
        .ProducesIdempotencyErrors();

        return builder;
    }

    private static async Task<Ok<Guid>> CreateItemEvent(
        ItemEventCreateDto request,
        [FromHeader(Name = IdempotencyEndpointExtensions.KeyHeaderName)] Guid? idempotencyKey,
        IdempotencyOutcome outcome,
        HttpContext httpContext,
        ICommandHandler<ItemEventCreateCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var command = new ItemEventCreateCommand(request, idempotencyKey);

        var response = await handler.HandleAsync(command, cancellationToken);

        httpContext.Response.MarkIfReplayed(outcome);

        return TypedResults.Ok(response);
    }

    #endregion Create event
}

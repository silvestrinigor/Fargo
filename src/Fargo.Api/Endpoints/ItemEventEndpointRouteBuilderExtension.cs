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

/// <remarks>
/// An item event belongs to its article. An article's events are listed and recorded under the article; the flat
/// list reads across every article the caller can access.
/// </remarks>
public static class ItemEventEndpointRouteBuilderExtension
{
    public static void MapFargoItemEvent(this IEndpointRouteBuilder builder)
    {
        var all = builder.MapItemEventsGroup();

        all.MapGetItemEvents();

        var ofArticle = builder.MapArticleItemEventsGroup();

        ofArticle.MapGetArticleItemEvents();

        ofArticle.MapCreateItemEvent();
    }

    private static RouteGroupBuilder MapItemEventsGroup(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("ItemEvents", "/item-events")
        .RequireAuthorization()
        .WithTags("ItemEvents")
        .RequireRateLimiting("general-authenticated");

        return group;
    }

    private static RouteGroupBuilder MapArticleItemEventsGroup(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("ArticleItemEvents", "/articles/{articleGuid:guid}/item-events")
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
        .WithSummary("Gets item events across articles")
        .WithDescription("Retrieves a paginated list of item events of every article the caller can access, optionally filtered by article, event type, actor, and time period, oldest first by default, including the total number of matching entries. Use sort to order the list: occurredat, itemeventtype or articleguid, prefixed with - for descending. Item events belong to their article and are deleted with it. When event retention is set, older stock events are replaced by OpeningBalance events, whose compaction field says how many events they replace and up to when. Requires the ReadItemEvents permission.")
        .Produces<PagedResult<ItemEventDto>>(StatusCodes.Status200OK);

        return builder;
    }

    private static async Task<Ok<PagedResult<ItemEventDto>>> GetManyItemEventsAsync(
        Page? page,
        Limit? limit,
        Guid? articleGuid,
        ItemEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<ItemEventsQuery, PagedResult<ItemEventDto>> handler,
        CancellationToken cancellationToken)
        => await GetPageAsync(page, limit, articleGuid, eventType, actorGuid, periodStart, periodEnd, sort, handler, cancellationToken);

    private static IEndpointRouteBuilder MapGetArticleItemEvents(this IEndpointRouteBuilder builder)
    {
        builder
        .MapGet("/", GetManyArticleItemEventsAsync)
        .WithName("GetArticleItemEvents")
        .WithSummary("Gets the item events of an article")
        .WithDescription("Retrieves a paginated list of the item events of one article, optionally filtered by event type, actor, and time period, oldest first by default, including the total number of matching entries. Use sort to order the list: occurredat, itemeventtype or articleguid, prefixed with - for descending. Item events belong to their article and are deleted with it. When event retention is set, older stock events are replaced by OpeningBalance events, whose compaction field says how many events they replace and up to when. Requires the ReadItemEvents permission and access to the article.")
        .Produces<PagedResult<ItemEventDto>>(StatusCodes.Status200OK);

        return builder;
    }

    private static async Task<Ok<PagedResult<ItemEventDto>>> GetManyArticleItemEventsAsync(
        Guid articleGuid,
        Page? page,
        Limit? limit,
        ItemEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<ItemEventsQuery, PagedResult<ItemEventDto>> handler,
        CancellationToken cancellationToken)
        => await GetPageAsync(page, limit, articleGuid, eventType, actorGuid, periodStart, periodEnd, sort, handler, cancellationToken);

    private static async Task<Ok<PagedResult<ItemEventDto>>> GetPageAsync(
        Page? page,
        Limit? limit,
        Guid? articleGuid,
        ItemEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<ItemEventsQuery, PagedResult<ItemEventDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new ItemEventsQuery(withPagination, articleGuid, eventType, actorGuid, periodStart, periodEnd, sort);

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
        .WithSummary("Records an item event of an article")
        .WithDescription("Records a new item event for an event-tracked article. The eventType selects the kind: a movement of a quantity between containers, or the creation or deletion of a quantity of stock in a container, or stock that was lost (it leaves the container, like a deletion) or found (it enters one, like a creation); the lost and found types need the MarkItemLost permission instead of CreateItem. The maintenance service records an expired event for each item whose shelf life ended; it moves nothing. Event-based stock is not unit-tracked, so a single creation or deletion can cover many units. Returns the identifier of the recorded event. Only valid for articles whose tracking mode is Event. Item events are append-only: they are never edited or deleted through the API. An event dated (occurredAt) before the stock history horizon of the article, the cutoff of event retention, is rejected with 400. Send an Idempotency-Key header (a GUID) to make the request safe to retry: a retry with the same key returns the first result instead of recording the event again. Use a new key for a different request. A container's maximum mass is not enforced by default: set enforceMaxMass to true to reject the request when the destination container would exceed it (each item counts as its article's mass, a moved container with everything inside it, event-tracked stock as quantity times unit mass; articles without a mass count as zero). The maximum area is not enforced by default either: set enforceMaxArea to true to reject the request when the footprints of what is directly inside the destination container would exceed it (the footprint of an article is its first two dimensions multiplied, stock is not stacked, a moved container takes its own footprint only, event-tracked stock counts as quantity times footprint, and articles without a footprint count as zero).")
        .Produces<Guid>(StatusCodes.Status200OK)
        .ProducesIdempotencyErrors();

        return builder;
    }

    private static async Task<Ok<Guid>> CreateItemEvent(
        Guid articleGuid,
        ItemEventCreateDto request,
        [FromHeader(Name = IdempotencyEndpointExtensions.KeyHeaderName)] Guid? idempotencyKey,
        IdempotencyOutcome outcome,
        HttpContext httpContext,
        ICommandHandler<ItemEventCreateCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var command = new ItemEventCreateCommand(articleGuid, request, idempotencyKey);

        var response = await handler.HandleAsync(command, cancellationToken);

        httpContext.Response.MarkIfReplayed(outcome);

        return TypedResults.Ok(response);
    }

    #endregion Create event
}

using Fargo.RestApi.Versioning;
using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Idempotency;
using Fargo.Application.Queries.Items;
using Fargo.Core.Events;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Fargo.RestApi.Endpoints;

/// <remarks>
/// An item event belongs to its article. The events are listed, optionally for one article with the articleGuid
/// filter, and recorded with the article in the body.
/// </remarks>
public static class ArticleItemEventEndpointRouteBuilderExtension
{
    public static void MapFargoArticleItemEvent(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapArticleItemEventsGroup();

        group.MapGetArticleItemEvents();

        group.MapCreateArticleItemEvent();
    }

    private static RouteGroupBuilder MapArticleItemEventsGroup(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("ArticleItemEvents", "/article-item-events")
        .RequireAuthorization()
        .WithTags("ArticleItemEvents")
        .RequireRateLimiting("general-authenticated");

        return group;
    }

    #region Get Many

    private static IEndpointRouteBuilder MapGetArticleItemEvents(this IEndpointRouteBuilder builder)
    {
        builder
        .MapGet("/", GetManyArticleItemEventsAsync)
        .WithName("GetArticleItemEvents")
        .WithSummary("Gets item events")
        .WithDescription("Retrieves a paginated list of the item events of every article the caller can access, optionally filtered by article, event type, actor, and time period, oldest first by default, including the total number of matching entries. Use sort to order the list: occurredat, articleitemeventtype or articleguid, prefixed with - for descending. Item events belong to their article and are deleted with it. The types are Moved, Added, Removed, Lost, Found and OpeningBalance. Entity-tracked items get an event here too when they are created (Added), moved (Moved), lost, found or deleted (Removed), with their itemGuid; their own history, which is deleted with the item, is at /item-events. When event retention is set, older stock events are replaced by OpeningBalance events, whose compaction field says how many events they replace and up to when. Requires the ReadArticleItemEvents permission.")
        .Produces<PagedResult<ArticleItemEventDto>>(StatusCodes.Status200OK);

        return builder;
    }

    private static async Task<Ok<PagedResult<ArticleItemEventDto>>> GetManyArticleItemEventsAsync(
        Page? page,
        Limit? limit,
        Guid? articleGuid,
        ArticleItemEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<ArticleItemEventsQuery, PagedResult<ArticleItemEventDto>> handler,
        CancellationToken cancellationToken)
        => await GetPageAsync(page, limit, articleGuid, eventType, actorGuid, periodStart, periodEnd, sort, handler, cancellationToken);

    private static async Task<Ok<PagedResult<ArticleItemEventDto>>> GetPageAsync(
        Page? page,
        Limit? limit,
        Guid? articleGuid,
        ArticleItemEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<ArticleItemEventsQuery, PagedResult<ArticleItemEventDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new ArticleItemEventsQuery(withPagination, articleGuid, eventType, actorGuid, periodStart, periodEnd, sort);

        var response = await handler.HandleAsync(query, cancellationToken);

        return TypedResults.Ok(response);
    }

    #endregion Get Many

    #region Create event

    private static IEndpointRouteBuilder MapCreateArticleItemEvent(this IEndpointRouteBuilder builder)
    {
        builder
        .MapPost("/", CreateArticleItemEvent)
        .WithName("CreateArticleItemEvent")
        .WithSummary("Records an item event of an article")
        .WithDescription("Records a new item event for the event-tracked article given by articleGuid in the body. The eventType selects the kind: Moved, a quantity moving between containers; Added or Removed, a quantity of stock entering or leaving a container; or stock that was Lost (it leaves the container, like a removal) or Found (it enters one, like an addition). The lost and found types need the MarkItemLost permission instead of CreateItem. Event-based stock is not unit-tracked, so a single addition or removal can cover many units. Returns the identifier of the recorded event. Only valid for articles whose tracking mode is Event. Item events are append-only: they are never edited or deleted through the API. An event dated (occurredAt) before the stock history horizon of the article, the cutoff of event retention, is rejected with 400. Send an Idempotency-Key header (a GUID) to make the request safe to retry: a retry with the same key returns the first result instead of recording the event again. Use a new key for a different request. A container's maximum mass is not enforced by default: set enforceMaxMass to true to reject the request when the destination container would exceed it (each item counts as its article's mass, a moved container with everything inside it, event-tracked stock as quantity times unit mass; articles without a mass count as zero). The maximum volume is not enforced by default either: set enforceMaxVolume to true to reject the request when the volumes of what is directly inside the destination container would exceed it (the volume of an article is its three dimensions multiplied, stock is not stacked, a moved container takes its own volume only, event-tracked stock counts as quantity times volume, and articles without a volume count as zero).")
        .Produces<Guid>(StatusCodes.Status200OK)
        .ProducesIdempotencyErrors();

        return builder;
    }

    private static async Task<Ok<Guid>> CreateArticleItemEvent(
        ArticleItemEventCreateDto request,
        [FromHeader(Name = IdempotencyEndpointExtensions.KeyHeaderName)] Guid? idempotencyKey,
        IdempotencyOutcome outcome,
        HttpContext httpContext,
        ICommandHandler<ArticleItemEventCreateCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var command = new ArticleItemEventCreateCommand(request, idempotencyKey);

        var response = await handler.HandleAsync(command, cancellationToken);

        httpContext.Response.MarkIfReplayed(outcome);

        return TypedResults.Ok(response);
    }

    #endregion Create event
}

using Fargo.RestApi.Versioning;
using Fargo.Application.Abstractions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Queries.Articles;
using Fargo.Core.Events;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

/// <remarks>
/// The history of what happened to articles: created, edited, activated, deactivated, partitions changed. It
/// belongs to the article and is deleted with it, so there is no deletion event.
/// </remarks>
public static class ArticleEventEndpointRouteBuilderExtension
{
    public static void MapFargoArticleEvent(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("ArticleEvents", "/article-events")
        .RequireAuthorization()
        .WithTags("ArticleEvents")
        .RequireRateLimiting("general-authenticated");

        group
        .MapGet("/", GetManyArticleEventsAsync)
        .WithName("GetArticleEvents")
        .WithSummary("Gets article events")
        .WithDescription("Retrieves a paginated list of article events (created, edited, activated, deactivated, partitions changed) of every article the caller can access, optionally filtered by article, event type, actor, and time period, oldest first by default, including the total number of matching entries. An edit lists the names of the changed fields, never their values. Use sort to order the list: occurredat, articleeventtype or articleguid, prefixed with - for descending. Article events belong to their article and are deleted with it, so there is no deletion event. Requires the ReadArticleEvents permission.")
        .Produces<PagedResult<ArticleEventDto>>(StatusCodes.Status200OK);
    }

    private static async Task<Ok<PagedResult<ArticleEventDto>>> GetManyArticleEventsAsync(
        Page? page,
        Limit? limit,
        Guid? articleGuid,
        ArticleEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<ArticleEventsQuery, PagedResult<ArticleEventDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new ArticleEventsQuery(withPagination, articleGuid, eventType, actorGuid, periodStart, periodEnd, sort);

        return TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
    }
}

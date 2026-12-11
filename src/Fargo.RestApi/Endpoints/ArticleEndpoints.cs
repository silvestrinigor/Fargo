using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Articles;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Queries.Articles;
using Fargo.Core.Informations;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Fargo.RestApi.Endpoints;

public static class ArticleEndpoints
{
    public static void MapArticleEndpoints(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapAuthenticatedGroup("Articles", "/articles");

        group.MapGet("/{articleGuid:guid}", GetArticleByGuidAsync)
            .WithName("GetArticle")
            .WithSummary("Gets a single article by guid")
            .WithDescription("Retrieves a single article by its unique identifier.")
            .Produces<ArticleDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/external-id/{articleExternalId}", GetArticleByExternalIdAsync)
            .WithName("GetArticleByExternalId")
            .WithSummary("Gets a single article by external id")
            .WithDescription("Retrieves a single article by the identifier assigned to it by another system, such as a barcode.")
            .Produces<ArticleDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{articleGuid:guid}/inventory", GetArticleInventoryByGuidAsync)
            .WithName("GetArticleInventory")
            .WithSummary("Gets a article inventory by guid")
            .WithDescription("Retrieves the inventory count for an article. When 'at' is supplied, the count is reconstructed from the item containment history as it was at that instant.")
            .Produces<ArticleInventoryDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/", GetManyArticleAsync)
            .WithName("GetArticles")
            .WithSummary("Gets multiple articles")
            .WithDescription("Retrieves a paginated list of articles, including the total number of matching entries.")
            .Produces<PagedResult<ArticleDto>>(StatusCodes.Status200OK);

        group.MapPost("/", CreateArticleAsync)
            .WithName("CreateArticle")
            .WithSummary("Creates a new article")
            .WithDescription("Creates a new article with optional partitions, external id, and active state. Returns the generated identifier.")
            .Produces<Guid>(StatusCodes.Status201Created);

        group.MapPatch("/{articleGuid:guid}", UpdateArticleAsync)
            .WithName("PatchArticle")
            .WithSummary("Updates part of an existing article")
            .WithDescription("Updates only article fields included in the request body. Use the partitions endpoint to change the partitions of the article.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPut("/{articleGuid:guid}/is-active", SetActive)
            .WithName("SetArticleActive")
            .WithSummary("Activates or deactivates an article")
            .WithDescription("Sets whether the article is active. An inactive article cannot get new items or new stock events, and cannot be used as the source of a variation, pack or kit, nor added to a container's allowed articles or a supply order. Its existing items and stock stay and can still be moved and deleted. Requires the ActivateArticle permission, which is separate from the edit permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{articleGuid:guid}/partitions", SetPartitions)
            .WithName("SetArticlePartitions")
            .WithSummary("Changes the partitions of an article")
            .WithDescription("Adds and removes the partitions the an article belongs to in one request. At least one partition is required and none may be in both lists. The caller needs access to every partition it touches. Requires the ChangeArticlePartitions permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{articleGuid:guid}", DeleteArticleAsync)
            .WithName("DeleteArticle")
            .WithSummary("Deletes an article")
            .WithDescription("Deletes the specified article from the system.")
            .Produces(StatusCodes.Status204NoContent);
    }

    private static async Task<Results<Ok<ArticleDto>, NotFound>> GetArticleByGuidAsync(
        Guid articleGuid,
        IQueryHandler<ArticleByGuidQuery, ArticleDto?> handler,
        CancellationToken cancellationToken)
    {
        var query = new ArticleByGuidQuery(articleGuid);

        var response = await handler.HandleAsync(query, cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    private static async Task<Results<Ok<ArticleDto>, NotFound>> GetArticleByExternalIdAsync(
        ExternalId articleExternalId,
        IQueryHandler<ArticleByExternalIdQuery, ArticleDto?> handler,
        CancellationToken cancellationToken)
    {
        var query = new ArticleByExternalIdQuery(articleExternalId);

        var response = await handler.HandleAsync(query, cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    private static async Task<Results<Ok<ArticleInventoryDto>, NotFound>> GetArticleInventoryByGuidAsync(
        Guid articleGuid,
        Guid[]? insideItemContainerGuids,
        bool? includeDescendents,
        DateTimeOffset? at,
        IQueryHandler<ArticleInventoryByGuidQuery, ArticleInventoryDto?> handler,
        CancellationToken cancellationToken)
    {
        var query = new ArticleInventoryByGuidQuery(articleGuid, insideItemContainerGuids, includeDescendents ?? true, at);

        var response = await handler.HandleAsync(query, cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    private static async Task<Ok<PagedResult<ArticleDto>>> GetManyArticleAsync(
        Page? page, Limit? limit,
        Guid[]? childOfAnyOfThesePartitions,
        Sort? sort,
        string? search,
        IQueryHandler<ArticlesQuery, PagedResult<ArticleDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(
            page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new ArticlesQuery(
            withPagination,
            childOfAnyOfThesePartitions,
            sort,
            search);

        var response = await handler.HandleAsync(query, cancellationToken);

        return TypedResults.Ok(response);
    }

    private static async Task<Created<Guid>> CreateArticleAsync(
        ArticleCreateDto request,
        HttpRequest httpRequest,
        ICommandHandler<ArticleCreateCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var command = new ArticleCreateCommand(request);

        var articleGuid = await handler.HandleAsync(command, cancellationToken);

        return httpRequest.CreatedChild(articleGuid, articleGuid);
    }

    private static async Task<NoContent> UpdateArticleAsync(
        Guid articleGuid,
        ArticleUpdateDto request,
        ICommandHandler<ArticleUpdateCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new ArticleUpdateCommand(articleGuid, request);

        await handler.HandleAsync(command, cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> SetActive(
        Guid articleGuid,
        ActiveStateDto request,
        ICommandHandler<ArticleSetActiveCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ArticleSetActiveCommand(articleGuid, request.IsActive), cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> SetPartitions(
        Guid articleGuid,
        PartitionMembershipsChangeDto request,
        ICommandHandler<ArticleSetPartitionsCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ArticleSetPartitionsCommand(articleGuid, request), cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> DeleteArticleAsync(
        Guid articleGuid,
        ICommandHandler<ArticleDeleteCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new ArticleDeleteCommand(articleGuid);

        await handler.HandleAsync(command, cancellationToken);

        return TypedResults.NoContent();
    }
}

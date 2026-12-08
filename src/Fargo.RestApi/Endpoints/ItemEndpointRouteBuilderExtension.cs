using Fargo.RestApi.Versioning;
using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Idempotency;
using Fargo.Application.Queries.Items;
using Fargo.Core.Entities.Items;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Fargo.RestApi.Endpoints;

public static class ItemEndpointRouteBuilderExtension
{
    public static void MapFargoItem(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapItemGroup();

        group.MapGetItemByGuid();

        group.MapGetItemLocationByGuid();

        group.MapGetItemMovimentsByGuid();

        group.MapGetItemContainerInventoryByGuid();

        group.MapGetItemContainerUsageByGuid();

        group.MapGetItems();

        group.MapCreateItem();

        group.MapSetItemPartitions();

        group.MapSetItemLocation();

        group.MapRemoveItemFromContainer();

        group.MapSetItemLost();

        group.MapDeleteItem();
    }

    private static RouteGroupBuilder MapItemGroup(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("Items", "/items")
        .RequireAuthorization()
        .WithTags("Items")
        .RequireRateLimiting("general-authenticated");

        return group;
    }

    #region Get Single

    private static IEndpointRouteBuilder MapGetItemByGuid(this IEndpointRouteBuilder builder)
    {
        builder.MapGet("/{itemGuid:guid}", GetSingleItem)
            .WithName("GetItem")
            .WithSummary("Gets a single item")
            .WithDescription("Retrieves a single item by its unique identifier.")
            .Produces<ItemDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return builder;
    }

    private static async Task<Results<Ok<ItemDto>, NotFound>> GetSingleItem(
        Guid itemGuid,
        IQueryHandler<ItemSingleQuery, ItemDto?> handler,
        CancellationToken cancellationToken
    )
    {
        var query = new ItemSingleQuery(itemGuid);

        var response = await handler.HandleAsync(query, cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    #endregion

    #region Get location

    private static IEndpointRouteBuilder MapGetItemLocationByGuid(this IEndpointRouteBuilder builder)
    {
        builder.MapGet("/{itemGuid:guid}/location", GetItemLocationByGuid)
            .WithName("GetItemLocation")
            .WithSummary("Gets the item location")
            .WithDescription("Retrieves the containment chain of an item: the item followed by each of its parent containers. The list is ordered from the item itself (first element) outward to its root container (last element). When 'at' is supplied, the chain is reconstructed from the containment history as it was at that instant.")
            .Produces<IReadOnlyCollection<ItemDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return builder;
    }

    private static async Task<Results<Ok<IReadOnlyCollection<ItemDto>>, NotFound>> GetItemLocationByGuid(
        Guid itemGuid,
        DateTimeOffset? at,
        IQueryHandler<ItemLocationQuery, IReadOnlyCollection<ItemDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new ItemLocationQuery(itemGuid, at);

        var response = await handler.HandleAsync(query, cancellationToken);

        return response.Count == 0 ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    #endregion

    #region Get moviments history

    private static IEndpointRouteBuilder MapGetItemMovimentsByGuid(this IEndpointRouteBuilder builder)
    {
        builder.MapGet("/{itemGuid:guid}/moviments", GetItemMovimentsByGuid)
            .WithName("GetItemMoviments")
            .WithSummary("Gets the item moviments")
            .WithDescription("Retrieves a list of moviments that represents the moviment history of item.")
            .Produces<IReadOnlyCollection<ItemMovimentDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return builder;
    }

    private static async Task<Results<Ok<IReadOnlyCollection<ItemMovimentDto>>, NotFound>> GetItemMovimentsByGuid(
        Guid itemGuid,
        IQueryHandler<ItemMovimentsQuery, IReadOnlyCollection<ItemMovimentDto>?> handler,
        CancellationToken cancellationToken)
    {
        var query = new ItemMovimentsQuery(itemGuid);

        var response = await handler.HandleAsync(query, cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    #endregion

    #region Get inventory

    private static IEndpointRouteBuilder MapGetItemContainerInventoryByGuid(this IEndpointRouteBuilder builder)
    {
        builder.MapGet("/{itemGuid:guid}/inventory", GetItemContainerInventoryByGuid)
            .WithName("GetItemContainerInventory")
            .WithSummary("Gets the item container inventory")
            .WithDescription("Retrieves the per-article inventory contained in the item container. When 'at' is supplied, the inventory is reconstructed from the containment history as it was at that instant.")
            .Produces<IReadOnlyCollection<ItemContainerInventoryDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return builder;
    }

    private static async Task<Results<Ok<IReadOnlyCollection<ItemContainerInventoryDto>>, NotFound>> GetItemContainerInventoryByGuid(
        Guid itemGuid,
        DateTimeOffset? at,
        IQueryHandler<ItemContainerInventoryByGuidQuery, IReadOnlyCollection<ItemContainerInventoryDto>?> handler,
        CancellationToken cancellationToken)
    {
        var query = new ItemContainerInventoryByGuidQuery(itemGuid, At: at);

        var response = await handler.HandleAsync(query, cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    #endregion

    #region Get usage

    private static IEndpointRouteBuilder MapGetItemContainerUsageByGuid(this IEndpointRouteBuilder builder)
    {
        builder.MapGet("/{itemGuid:guid}/usage", GetItemContainerUsageByGuid)
            .WithName("GetItemContainerUsage")
            .WithSummary("Gets the item container usage")
            .WithDescription("Retrieves the mass used inside the item container, including the containers nested in it, against its maximum mass. The utilization percentage is above 100 when the container holds more than its maximum, and the maximum and the percentage are null when the container has none. Items and event-tracked articles without a mass count as zero, and containsItemsWithoutMass tells whether there are any. The figure is stored and kept up to date in the background; calculatedAt is when the oldest stored figure behind the result was calculated, and a container that is waiting to be recalculated is calculated on the spot. Responds 400 when the item is not a container.")
            .Produces<ItemContainerUsageDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return builder;
    }

    private static async Task<Results<Ok<ItemContainerUsageDto>, NotFound>> GetItemContainerUsageByGuid(
        Guid itemGuid,
        IQueryHandler<ItemContainerUsageQuery, ItemContainerUsageDto?> handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(new ItemContainerUsageQuery(itemGuid), cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    #endregion

    #region Get Many

    private static IEndpointRouteBuilder MapGetItems(this IEndpointRouteBuilder builder)
    {
        builder.MapGet("/", GetManyItem)
            .WithName("GetItems")
            .WithSummary("Gets multiple items")
            .WithDescription("Retrieves a paginated list of items, including the total number of matching entries. Filter by status to list the lost items (a lost item is in no container; its lostFromContainerGuid says where it was). Filter by expiresBefore (an instant, inclusive) to list the items that expire at or before it: use the current time for the items that already expired, or a later one for those that expire soon. An item expires at its producedAt plus the shelf life of its article; an item without a production date, or whose article has no shelf life, never expires and never matches. Sort by expiresat to list the items that expire first.")
            .Produces<PagedResult<ItemDto>>(StatusCodes.Status200OK);

        return builder;
    }

    private static async Task<Ok<PagedResult<ItemDto>>> GetManyItem(
        int? page,
        int? limit,
        Guid[]? childOfAnyOfThesePartitions,
        Sort? sort,
        string? search,
        ItemStatus? status,
        DateTimeOffset? expiresBefore,
        IQueryHandler<ItemsQuery, PagedResult<ItemDto>> handler,
        CancellationToken cancellationToken
    )
    {
        var withPagination = new Pagination(
            new Page(page ?? Page.FirstPage.Value),
            new Limit(limit ?? Limit.MaxLimit.Value));

        var query = new ItemsQuery(
            withPagination,
            childOfAnyOfThesePartitions,
            sort,
            search,
            status,
            expiresBefore);

        var response = await handler.HandleAsync(query, cancellationToken);

        return TypedResults.Ok(response);
    }

    #endregion Get Many

    #region Create

    private static IEndpointRouteBuilder MapCreateItem(this IEndpointRouteBuilder builder)
    {
        builder.MapPost("/", CreateItem)
            .WithName("CreateItem")
            .WithSummary("Creates a new item")
            .WithDescription("Creates a new item with optional partitions and an optional production date (producedAt, never in the future), which is when the unit was produced and not when it is created here: the shelf life of its article counts from it, and without it the item does not expire. It cannot be changed afterwards. Set producedNow to true instead when the unit was produced when the item is created: the production date is then the instant of the creation (the same as the time of its creation event); it cannot be combined with producedAt. Returns the generated identifier. Send an Idempotency-Key header (a GUID) to make the request safe to retry: a retry with the same key returns the first result instead of creating another item. Use a new key for a different request. A container's maximum mass is not enforced by default: set enforceMaxMass to true to reject the request when the destination container would exceed it (each item counts as its article's mass, a moved container with everything inside it, event-tracked stock as quantity times unit mass; articles without a mass count as zero). The maximum volume is not enforced by default either: set enforceMaxVolume to true to reject the request when the volumes of what is directly inside the destination container would exceed it (the volume of an article is its three dimensions multiplied, stock is not stacked, a moved container takes its own volume only, event-tracked stock counts as quantity times volume, and articles without a volume count as zero).")
            .Produces<Guid>(StatusCodes.Status201Created)
            .ProducesIdempotencyErrors();

        return builder;
    }

    private static async Task<Created<Guid>> CreateItem(
        ItemCreateDto request,
        [FromHeader(Name = IdempotencyEndpointExtensions.KeyHeaderName)] Guid? idempotencyKey,
        IdempotencyOutcome outcome,
        HttpContext httpContext,
        ICommandHandler<ItemCreateCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var command = new ItemCreateCommand(request, idempotencyKey);

        var response = await handler.HandleAsync(command, cancellationToken);

        httpContext.Response.MarkIfReplayed(outcome);

        return httpContext.Request.CreatedChild(response, response);
    }

    #endregion Create

    #region Set partitions

    private static IEndpointRouteBuilder MapSetItemPartitions(this IEndpointRouteBuilder builder)
    {
        builder.MapPut("/{itemGuid:guid}/partitions", SetPartitions)
            .WithName("SetItemPartitions")
            .WithSummary("Changes the partitions of an item")
            .WithDescription("Adds and removes the partitions the an item belongs to in one request. At least one partition is required and none may be in both lists. The caller needs access to every partition it touches. Moving the item to another container is a separate operation. Requires the ChangeItemPartitions permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return builder;
    }

    private static async Task<NoContent> SetPartitions(
        Guid itemGuid,
        PartitionMembershipsChangeDto request,
        ICommandHandler<ItemSetPartitionsCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ItemSetPartitionsCommand(itemGuid, request), cancellationToken);

        return TypedResults.NoContent();
    }

    #endregion Set partitions

    #region Set location

    private static IEndpointRouteBuilder MapSetItemLocation(this IEndpointRouteBuilder builder)
    {
        builder.MapPut("/{itemGuid:guid}/location", SetItemLocation)
            .WithName("SetItemLocation")
            .WithSummary("Places an item inside a container")
            .WithDescription("Sets the parent container of the item, recording a movement. Placing an item in the container it is already in does nothing. Requires the MoveItem permission, which is separate from the edit permission. A container's maximum mass is not enforced by default: set enforceMaxMass to true to reject the request when the destination container would exceed it (each item counts as its article's mass, a moved container with everything inside it, event-tracked stock as quantity times unit mass; articles without a mass count as zero). The maximum volume is not enforced by default either: set enforceMaxVolume to true to reject the request when the volumes of what is directly inside the destination container would exceed it (the volume of an article is its three dimensions multiplied, stock is not stacked, a moved container takes its own volume only, event-tracked stock counts as quantity times volume, and articles without a volume count as zero).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return builder;
    }

    private static async Task<NoContent> SetItemLocation(
        Guid itemGuid,
        ItemSetLocationDto request,
        ICommandHandler<ItemSetLocationCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new ItemSetLocationCommand(itemGuid, request.ParentItemContainerGuid, request.EnforceMaxMass, request.EnforceMaxVolume);

        await handler.HandleAsync(command, cancellationToken);

        return TypedResults.NoContent();
    }

    private static IEndpointRouteBuilder MapSetItemLost(this IEndpointRouteBuilder builder)
    {
        builder.MapPut("/{itemGuid:guid}/lost", SetItemLost)
            .WithName("SetItemLost")
            .WithSummary("Marks an item lost or found")
            .WithDescription("Marks the item lost (isLost true) or found (isLost false). A lost item leaves its container, which it remembers, so it is in no inventory and takes no capacity; it cannot be moved or placed in a container until it is found, and nothing can be placed inside a lost container. What is inside a lost container stays inside it. A fixed item cannot be marked lost. Finding an item puts it in parentItemContainerGuid when given, otherwise back in the container it was lost from, or leaves it loose when that container no longer exists or is lost. A placement is checked like a move: cycles, the allow-list, and, with enforceMaxMass and enforceMaxVolume, the capacity of the container (see the location endpoint). Asking for the state the item already has does nothing. Each change records a lost or found item event. Requires the MarkItemLost permission. Lost event-tracked stock is recorded as item events of the lost and found types instead.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return builder;
    }

    private static async Task<NoContent> SetItemLost(
        Guid itemGuid,
        ItemSetLostDto request,
        ICommandHandler<ItemSetLostCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new ItemSetLostCommand(
            itemGuid, request.IsLost, request.ParentItemContainerGuid, request.EnforceMaxMass, request.EnforceMaxVolume);

        await handler.HandleAsync(command, cancellationToken);

        return TypedResults.NoContent();
    }

    private static IEndpointRouteBuilder MapRemoveItemFromContainer(this IEndpointRouteBuilder builder)
    {
        builder.MapDelete("/{itemGuid:guid}/location", RemoveItemFromContainer)
            .WithName("RemoveItemFromContainer")
            .WithSummary("Removes an item from its container")
            .WithDescription("Clears the parent container of the item, recording a movement with no destination. An item that is not in a container is left as it is. Requires the MoveItem permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return builder;
    }

    private static async Task<NoContent> RemoveItemFromContainer(
        Guid itemGuid,
        ICommandHandler<ItemRemoveFromContainerCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new ItemRemoveFromContainerCommand(itemGuid);

        await handler.HandleAsync(command, cancellationToken);

        return TypedResults.NoContent();
    }

    #endregion Set location
    #region Delete

    private static IEndpointRouteBuilder MapDeleteItem(this IEndpointRouteBuilder builder)
    {
        builder.MapDelete("/{itemGuid:guid}", DeleteItem)
            .WithName("DeleteItem")
            .WithSummary("Deletes an item")
            .WithDescription("Deletes the specified item from the system.")
            .Produces(StatusCodes.Status204NoContent);

        return builder;
    }

    private static async Task<NoContent> DeleteItem(
        Guid itemGuid,
        ICommandHandler<ItemDeleteCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new ItemDeleteCommand(itemGuid);

        await handler.HandleAsync(command, cancellationToken);

        return TypedResults.NoContent();
    }

    #endregion Delete
}

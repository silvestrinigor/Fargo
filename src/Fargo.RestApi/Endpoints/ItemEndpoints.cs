using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Queries.Items;
using Fargo.Core.Entities.Items;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Fargo.RestApi.Endpoints;

public static class ItemEndpoints
{
    public static void MapItemEndpoints(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapAuthenticatedGroup("Items", "/items");

        group.MapGet("/{itemGuid:guid}", GetSingleItem)
            .WithName("GetItem")
            .WithSummary("Gets a single item")
            .WithDescription("Retrieves a single item by its unique identifier.")
            .Produces<ItemDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{itemGuid:guid}/location", GetItemLocationByGuid)
            .WithName("GetItemLocation")
            .WithSummary("Gets the item location")
            .WithDescription("Retrieves the containment chain of an item: the item followed by each of its parent containers. The list is ordered from the item itself (first element) outward to its root container (last element). When 'at' is supplied, the chain is reconstructed from the containment history as it was at that instant.")
            .Produces<IReadOnlyCollection<ItemDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{itemGuid:guid}/moviments", GetItemMovimentsByGuid)
            .WithName("GetItemMoviments")
            .WithSummary("Gets the item moviments")
            .WithDescription("Retrieves a list of moviments that represents the moviment history of item.")
            .Produces<IReadOnlyCollection<ItemMovimentDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{itemGuid:guid}/inventory", GetItemContainerInventoryByGuid)
            .WithName("GetItemContainerInventory")
            .WithSummary("Gets the item container inventory")
            .WithDescription("Retrieves the per-article inventory contained in the item container. When 'at' is supplied, the inventory is reconstructed from the containment history as it was at that instant.")
            .Produces<IReadOnlyCollection<ItemContainerInventoryDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{itemGuid:guid}/usage", GetItemContainerUsageByGuid)
            .WithName("GetItemContainerUsage")
            .WithSummary("Gets the item container usage")
            .WithDescription("Retrieves the mass used inside the item container, including the containers nested in it, against its maximum mass. The utilization percentage is above 100 when the container holds more than its maximum, and the maximum and the percentage are null when the container has none. Items and event-tracked articles without a mass count as zero, and containsItemsWithoutMass tells whether there are any. The figure is stored and kept up to date in the background; calculatedAt is when the oldest stored figure behind the result was calculated, and a container that is waiting to be recalculated is calculated on the spot. Responds 400 when the item is not a container.")
            .Produces<ItemContainerUsageDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/", GetManyItem)
            .WithName("GetItems")
            .WithSummary("Gets multiple items")
            .WithDescription("Retrieves a paginated list of items, including the total number of matching entries. Filter by status to list the lost items (a lost item is in no container; its lostFromContainerGuid says where it was). Filter by expiresBefore (an instant, inclusive) to list the items that expire at or before it: use the current time for the items that already expired, or a later one for those that expire soon. An item expires at its producedAt plus the shelf life of its article; an item without a production date, or whose article has no shelf life, never expires and never matches. Sort by expiresat to list the items that expire first. Filter by articleGuid to list the items of one article. The search matches the item's own name, case-insensitively; an item without a name never matches, and the article is not searched.")
            .Produces<PagedResult<ItemSummaryDto>>(StatusCodes.Status200OK);

        group.MapPost("/", CreateItem)
            .WithName("CreateItem")
            .WithSummary("Creates a new item")
            .WithDescription("Creates a new item with optional partitions and an optional production date (producedAt, never in the future), which is when the unit was produced and not when it is created here: the shelf life of its article counts from it, and without it the item does not expire. It cannot be changed afterwards. Set producedNow to true instead when the unit was produced when the item is created: the production date is then the instant of the creation (the same as the time of its creation event); it cannot be combined with producedAt. An optional name and description label this individual unit, separate from the article's. Returns the generated identifier. Send an Idempotency-Key header (a GUID) to make the request safe to retry: a retry with the same key returns the first result instead of creating another item. Use a new key for a different request. A container's maximum mass is not enforced by default: set enforceMaxMass to true to reject the request when the destination container would exceed it (each item counts as its article's mass, a moved container with everything inside it, event-tracked stock as quantity times unit mass; articles without a mass count as zero). The maximum volume is not enforced by default either: set enforceMaxVolume to true to reject the request when the volumes of what is directly inside the destination container would exceed it (the volume of an article is its three dimensions multiplied, stock is not stacked, a moved container takes its own volume only, event-tracked stock counts as quantity times volume, and articles without a volume count as zero).")
            .Produces<Guid>(StatusCodes.Status201Created)
            .ProducesIdempotencyErrors();

        group.MapPatch("/{itemGuid:guid}", UpdateItem)
            .WithName("UpdateItem")
            .WithSummary("Changes an item's name and note")
            .WithDescription("Changes the item's own optional name and note. A null field is left unchanged; an empty string clears it. The name and note are per item, separate from the article's. These are metadata, not stock or location, so the change records no item event. Requires the EditItem permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/assemble", AssembleItem)
            .WithName("AssembleItem")
            .WithSummary("Assembles a kit or pack item")
            .WithDescription("Builds one entity-tracked kit or pack item. For a normal kit or pack give componentItemGuids: exactly the set the kit definition requires, with, for each component article, as many items as the kit needs, no duplicates and nothing extra. Every component must be active and sit directly inside one and the same container; the new kit item is created in that container. Each component is consumed into the kit item, where it counts as no stock and cannot change until the kit is disassembled. A component that is itself a container must be empty. For a cross-mode pack (an entity-tracked pack of an event-tracked source) leave componentItemGuids empty and give containerGuid instead: the pack's worth of source stock is consumed from that container and one pack item is produced there; give restoreItemGuid to restore a consumed pack item of this article rather than create a new one. producedAt (never in the future) and partitionsToAdd apply to the new kit item. Returns the identifier of the new or restored pack item. An event-tracked kit is assembled through POST /article-item-events with eventType Assembled instead. Requires the AssembleArticle permission. Send an Idempotency-Key header (a GUID) to make the request safe to retry: a retry with the same key returns the first result instead of assembling again. Use a new key for a different request. enforceMaxMass and enforceMaxVolume reject the request when the container would exceed its maximum mass or volume once the kit replaces its components, off by default.")
            .Produces<Guid>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesIdempotencyErrors();

        group.MapPost("/disassemble", DisassembleItem)
            .WithName("DisassembleItem")
            .WithSummary("Disassembles a kit or pack item")
            .WithDescription("Takes one active entity-tracked kit or pack item apart, in the container it sits in. For a normal kit or pack: a kit item that Fargo assembled gets its consumed component items back, active again in that container; any other kit item (for example one received as a finished kit) gets new component items, so the component articles must be active; the kit item is then deleted, and the identifiers of the restored or created component items are returned. For a cross-mode pack (an entity-tracked pack of an event-tracked source) the pack's worth of source stock is produced in that container and the pack item becomes a consumed item a later assembly can restore; an empty list is returned, since event stock has no item guids. An event-tracked kit is disassembled through POST /article-item-events with eventType Disassembled instead. Requires the AssembleArticle permission. Send an Idempotency-Key header (a GUID) to make the request safe to retry. enforceMaxMass and enforceMaxVolume reject the request when the container would exceed its maximum mass or volume once the components replace the kit, off by default.")
            .Produces<IReadOnlyList<Guid>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesIdempotencyErrors();

        group.MapPut("/{itemGuid:guid}/partitions", SetPartitions)
            .WithName("SetItemPartitions")
            .WithSummary("Changes the partitions of an item")
            .WithDescription("Adds and removes the partitions the an item belongs to in one request. At least one partition is required and none may be in both lists. The caller needs access to every partition it touches. Moving the item to another container is a separate operation. Requires the ChangeItemPartitions permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{itemGuid:guid}/location", SetItemLocation)
            .WithName("SetItemLocation")
            .WithSummary("Places an item inside a container")
            .WithDescription("Sets the parent container of the item, recording a movement. Placing an item in the container it is already in does nothing. Requires the MoveItem permission, which is separate from the edit permission. A container's maximum mass is not enforced by default: set enforceMaxMass to true to reject the request when the destination container would exceed it (each item counts as its article's mass, a moved container with everything inside it, event-tracked stock as quantity times unit mass; articles without a mass count as zero). The maximum volume is not enforced by default either: set enforceMaxVolume to true to reject the request when the volumes of what is directly inside the destination container would exceed it (the volume of an article is its three dimensions multiplied, stock is not stacked, a moved container takes its own volume only, event-tracked stock counts as quantity times volume, and articles without a volume count as zero).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{itemGuid:guid}/location", RemoveItemFromContainer)
            .WithName("RemoveItemFromContainer")
            .WithSummary("Removes an item from its container")
            .WithDescription("Clears the parent container of the item, recording a movement with no destination. An item that is not in a container is left as it is. Requires the MoveItem permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{itemGuid:guid}/lost", SetItemLost)
            .WithName("SetItemLost")
            .WithSummary("Marks an item lost or found")
            .WithDescription("Marks the item lost (isLost true) or found (isLost false). A lost item keeps its container and position, so it is in no inventory and takes no capacity, but it can still be moved. Finding it only marks it active again; it stays where it is. Asking for the state the item already has does nothing. Each change records a lost or found item event. Requires the MarkItemLost permission. Lost event-tracked stock is recorded as item events of the lost and found types instead.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{itemGuid:guid}/fixed", SetItemFixed)
            .WithName("SetItemFixed")
            .WithSummary("Fixes an item in place or releases it")
            .WithDescription("Fixes the item in place (isFixed true) or releases it (isFixed false). A fixed item keeps its container and position but can no longer be moved into another container or removed from its container; releasing it lets it move again. It stays where it is either way. Asking for the state the item already has does nothing. Each change records a fixed or unfixed item event. A consumed item cannot be fixed or unfixed until its kit is disassembled. Requires the FixItem permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{itemGuid:guid}", DeleteItem)
            .WithName("DeleteItem")
            .WithSummary("Deletes an item")
            .WithDescription("Deletes the specified item from the system.")
            .Produces(StatusCodes.Status204NoContent);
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

    private static async Task<Results<Ok<IReadOnlyCollection<ItemMovimentDto>>, NotFound>> GetItemMovimentsByGuid(
        Guid itemGuid,
        IQueryHandler<ItemMovimentsQuery, IReadOnlyCollection<ItemMovimentDto>?> handler,
        CancellationToken cancellationToken)
    {
        var query = new ItemMovimentsQuery(itemGuid);

        var response = await handler.HandleAsync(query, cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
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

    private static async Task<Results<Ok<ItemContainerUsageDto>, NotFound>> GetItemContainerUsageByGuid(
        Guid itemGuid,
        IQueryHandler<ItemContainerUsageQuery, ItemContainerUsageDto?> handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(new ItemContainerUsageQuery(itemGuid), cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    private static async Task<Ok<PagedResult<ItemSummaryDto>>> GetManyItem(
        int? page,
        int? limit,
        Guid[]? childOfAnyOfThesePartitions,
        Sort? sort,
        string? search,
        ItemStatus? status,
        DateTimeOffset? expiresBefore,
        Guid[]? guids,
        Guid? parentContainer,
        bool? rootsOnly,
        Guid? articleGuid,
        IQueryHandler<ItemsQuery, PagedResult<ItemSummaryDto>> handler,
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
            expiresBefore,
            guids,
            parentContainer,
            rootsOnly,
            articleGuid);

        var response = await handler.HandleAsync(query, cancellationToken);

        return TypedResults.Ok(response);
    }

    private static async Task<Created<Guid>> CreateItem(
        ItemCreateDto request,
        [FromHeader(Name = IdempotencyEndpoints.KeyHeaderName)] Guid? idempotencyKey,
        HttpContext httpContext,
        ICommandHandler<ItemCreateCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var command = new ItemCreateCommand(request, idempotencyKey);

        var response = await handler.HandleAsync(command, cancellationToken);

        return httpContext.Request.CreatedChild(response, response);
    }

    private static async Task<NoContent> UpdateItem(
        Guid itemGuid,
        ItemUpdateDto request,
        ICommandHandler<ItemUpdateCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ItemUpdateCommand(itemGuid, request), cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<Ok<Guid>> AssembleItem(
        ItemAssembleDto request,
        [FromHeader(Name = IdempotencyEndpoints.KeyHeaderName)] Guid? idempotencyKey,
        ICommandHandler<ItemAssembleCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(new ItemAssembleCommand(request, idempotencyKey), cancellationToken);

        return TypedResults.Ok(response);
    }

    private static async Task<Ok<IReadOnlyList<Guid>>> DisassembleItem(
        ItemDisassembleDto request,
        [FromHeader(Name = IdempotencyEndpoints.KeyHeaderName)] Guid? idempotencyKey,
        ICommandHandler<ItemDisassembleCommand, IReadOnlyList<Guid>> handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(new ItemDisassembleCommand(request, idempotencyKey), cancellationToken);

        return TypedResults.Ok(response);
    }

    private static async Task<NoContent> SetPartitions(Guid itemGuid,
        PartitionMembershipsChangeDto request,
        ICommandHandler<ItemSetPartitionsCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ItemSetPartitionsCommand(itemGuid, request), cancellationToken);

        return TypedResults.NoContent();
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

    private static async Task<NoContent> SetItemLost(
        Guid itemGuid,
        ItemSetLostDto request,
        ICommandHandler<ItemSetLostCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new ItemSetLostCommand(itemGuid, request.IsLost);

        await handler.HandleAsync(command, cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> SetItemFixed(
        Guid itemGuid,
        ItemSetFixedDto request,
        ICommandHandler<ItemSetFixedCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new ItemSetFixedCommand(itemGuid, request.IsFixed);

        await handler.HandleAsync(command, cancellationToken);

        return TypedResults.NoContent();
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

    private static async Task<NoContent> DeleteItem(
        Guid itemGuid,
        ICommandHandler<ItemDeleteCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new ItemDeleteCommand(itemGuid);

        await handler.HandleAsync(command, cancellationToken);

        return TypedResults.NoContent();
    }
}

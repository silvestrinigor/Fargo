using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Stock;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Containers;
using Fargo.Application.Dtos.Stock;
using Fargo.Application.Queries.Containers;
using Fargo.Core.Events;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Fargo.RestApi.Endpoints;

/// <remarks>
/// The history of items, and the stock of event-tracked articles, which belongs to the container that holds it. The
/// POST endpoints record event-tracked stock; entity-tracked items record theirs through the item endpoints.
/// </remarks>
public static class ItemEventEndpoints
{
    private const string StockRules =
        " Only for event-tracked articles: entity-tracked stock is recorded through its items, under /items."
        + " The event belongs to the container, so reading it needs access to the container."
        + " An event dated (occurredAt) before the stock history horizon of the article, the cutoff of event retention, is rejected with 400."
        + " Send an Idempotency-Key header (a GUID) to make the request safe to retry: a retry with the same key returns the first result instead of recording again.";

    private const string CapacityRules =
        " Set enforceMaxMass to reject the request when the container would exceed its maximum mass (quantity times the article's mass; articles without a mass count as zero),"
        + " and enforceMaxVolume to reject it when it would exceed its maximum volume (quantity times the article's volume). Both are off by default.";

    public static void MapItemEventEndpoints(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapAuthenticatedGroup("ItemEvents", "/item-events");

        group.MapGet("/", GetManyItemEventsAsync)
            .WithName("GetItemEvents")
            .WithSummary("Gets item events")
            .WithDescription("Retrieves a paginated list of the events of every item the caller can access, optionally filtered by item, article, correlation, event type, actor, and time period, oldest first by default, including the total number of matching entries. "
                + "Item history: a created, moved, lost, found, consumed or restored event records the item entering or leaving a container: fromItemContainerGuid is the container it left and toItemContainerGuid the one it entered, null when it was or is loose. An expired event is recorded by the maintenance service when the shelf life of the item ends, with the system actor and no containers. A fixed or unfixed event records the item being fixed in place or released. A partitions changed event is recorded when the partitions of an item change. "
                + "A capacity changed event is recorded when the mass inside a container, nested containers included, moves it into another capacity band against its maximum mass: none (below 50%), half (50%), high (80%), critical (90%), reached (100%) or exceeded (above 100%). A higher band is recorded at once; a lower one only when the mass is 2 percentage points below the threshold of the band. It carries the previous and the new band, the used mass and the maximum mass, with the system actor. "
                + "Stock events (StockAdded, StockRemoved, StockMovedTo, StockMovedFrom, StockLost, StockFound, StockConsumed, StockProduced, StockOpeningBalance) belong to a container: itemGuid is the container, and they carry articleGuid, quantity and stockEffect, the increase or decrease of the container's own stock, nested containers not included. They name no other container and no item. A move is a StockMovedTo of the origin and a StockMovedFrom of the destination; the two, the events of a kit assembly, and the item event of an entity item with the stock events of its containers share a correlationGuid: filter by it to see the events of one operation that the caller can access. Entity items count as a quantity of 1, and their stock events are history only. When event retention is set, older stock events of event-tracked articles are replaced by StockOpeningBalance events with the system actor. "
                + "Events at the same instant list a stock decrease before an increase. Use sort to order the list: occurredat, itemeventtype or itemguid, prefixed with - for descending. Events belong to their item and are deleted with it. Requires the ReadItemEvents permission.")
            .Produces<PagedResult<ItemEventDto>>(StatusCodes.Status200OK);

        group.MapPost("/added", AddStockAsync)
            .WithName("AddStock")
            .WithSummary("Adds event-tracked stock to a container")
            .WithDescription("Records quantity of the event-tracked article entering the container as a StockAdded event. The article must be active. Returns the identifier of the event. Requires the CreateItem permission." + StockRules + CapacityRules)
            .Produces<Guid>(StatusCodes.Status200OK)
            .ProducesIdempotencyErrors();

        group.MapPost("/removed", RemoveStockAsync)
            .WithName("RemoveStock")
            .WithSummary("Removes event-tracked stock from a container")
            .WithDescription("Records quantity of the event-tracked article leaving the container for good as a StockRemoved event. Returns the identifier of the event. Requires the CreateItem permission." + StockRules)
            .Produces<Guid>(StatusCodes.Status200OK)
            .ProducesIdempotencyErrors();

        group.MapPost("/moved", MoveStockAsync)
            .WithName("MoveStock")
            .WithSummary("Moves event-tracked stock between containers")
            .WithDescription("Records quantity of the event-tracked article moving from one container to another, which can be nested inside the first: a StockMovedTo event of the origin and a StockMovedFrom event of the destination, saved together with one correlation. Needs access to both containers. Returns the correlation guid; list both events with GET /item-events?correlationGuid=. Capacity flags apply to the destination. Requires the CreateItem permission." + StockRules + CapacityRules)
            .Produces<Guid>(StatusCodes.Status200OK)
            .ProducesIdempotencyErrors();

        group.MapPost("/lost", MarkStockLostAsync)
            .WithName("MarkStockLost")
            .WithSummary("Marks event-tracked stock lost in a container")
            .WithDescription("Records quantity of the event-tracked article lost in the container as a StockLost event. It leaves the container's stock like a removal, and can come back with POST /item-events/found. Returns the identifier of the event. Requires the MarkItemLost permission." + StockRules)
            .Produces<Guid>(StatusCodes.Status200OK)
            .ProducesIdempotencyErrors();

        group.MapPost("/found", MarkStockFoundAsync)
            .WithName("MarkStockFound")
            .WithSummary("Marks lost event-tracked stock found in a container")
            .WithDescription("Records quantity of lost stock of the event-tracked article found in the container as a StockFound event. The article must be active. Returns the identifier of the event. Requires the MarkItemLost permission." + StockRules + CapacityRules)
            .Produces<Guid>(StatusCodes.Status200OK)
            .ProducesIdempotencyErrors();

        group.MapPost("/assembled", AssembleStockAsync)
            .WithName("AssembleStock")
            .WithSummary("Assembles event-tracked kits in a container")
            .WithDescription("Assembles quantity whole kits of the event-tracked kit or pack in articleGuid inside the container: a StockConsumed event for each component and a StockProduced event for the kit, all with one correlation. Rejected when the container holds too little of a component. Returns the correlation guid. Capacity flags check the net mass and volume the assembly adds. Requires the AssembleArticle permission." + StockRules + CapacityRules)
            .Produces<Guid>(StatusCodes.Status200OK)
            .ProducesIdempotencyErrors();

        group.MapPost("/disassembled", DisassembleStockAsync)
            .WithName("DisassembleStock")
            .WithSummary("Disassembles event-tracked kits in a container")
            .WithDescription("Disassembles quantity whole kits of the event-tracked kit or pack in articleGuid inside the container: a StockConsumed event for the kit and a StockProduced event for each component, all with one correlation. Rejected when the container holds too few kits or a component article is inactive. Returns the correlation guid. Capacity flags check the net mass and volume the disassembly adds. Requires the AssembleArticle permission." + StockRules + CapacityRules)
            .Produces<Guid>(StatusCodes.Status200OK)
            .ProducesIdempotencyErrors();
    }

    private static async Task<Ok<PagedResult<ItemEventDto>>> GetManyItemEventsAsync(
        Page? page,
        Limit? limit,
        Guid? itemGuid,
        Guid? articleGuid,
        Guid? correlationGuid,
        ItemEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<ItemEventsQuery, PagedResult<ItemEventDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new ItemEventsQuery(
            withPagination, itemGuid, eventType, actorGuid, periodStart, periodEnd, sort, articleGuid, correlationGuid);

        return TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
    }

    private static async Task<Ok<Guid>> AddStockAsync(
        StockIncreaseDto request,
        [FromHeader(Name = IdempotencyEndpoints.KeyHeaderName)] Guid? idempotencyKey,
        ICommandHandler<StockAddCommand, Guid> handler,
        CancellationToken cancellationToken)
        => TypedResults.Ok(await handler.HandleAsync(new StockAddCommand(request, idempotencyKey), cancellationToken));

    private static async Task<Ok<Guid>> RemoveStockAsync(
        StockDecreaseDto request,
        [FromHeader(Name = IdempotencyEndpoints.KeyHeaderName)] Guid? idempotencyKey,
        ICommandHandler<StockRemoveCommand, Guid> handler,
        CancellationToken cancellationToken)
        => TypedResults.Ok(await handler.HandleAsync(new StockRemoveCommand(request, idempotencyKey), cancellationToken));

    private static async Task<Ok<Guid>> MoveStockAsync(
        StockMoveDto request,
        [FromHeader(Name = IdempotencyEndpoints.KeyHeaderName)] Guid? idempotencyKey,
        ICommandHandler<StockMoveCommand, Guid> handler,
        CancellationToken cancellationToken)
        => TypedResults.Ok(await handler.HandleAsync(new StockMoveCommand(request, idempotencyKey), cancellationToken));

    private static async Task<Ok<Guid>> MarkStockLostAsync(
        StockDecreaseDto request,
        [FromHeader(Name = IdempotencyEndpoints.KeyHeaderName)] Guid? idempotencyKey,
        ICommandHandler<StockMarkLostCommand, Guid> handler,
        CancellationToken cancellationToken)
        => TypedResults.Ok(await handler.HandleAsync(new StockMarkLostCommand(request, idempotencyKey), cancellationToken));

    private static async Task<Ok<Guid>> MarkStockFoundAsync(
        StockIncreaseDto request,
        [FromHeader(Name = IdempotencyEndpoints.KeyHeaderName)] Guid? idempotencyKey,
        ICommandHandler<StockMarkFoundCommand, Guid> handler,
        CancellationToken cancellationToken)
        => TypedResults.Ok(await handler.HandleAsync(new StockMarkFoundCommand(request, idempotencyKey), cancellationToken));

    private static async Task<Ok<Guid>> AssembleStockAsync(
        StockAssemblyDto request,
        [FromHeader(Name = IdempotencyEndpoints.KeyHeaderName)] Guid? idempotencyKey,
        ICommandHandler<StockAssembleCommand, Guid> handler,
        CancellationToken cancellationToken)
        => TypedResults.Ok(await handler.HandleAsync(new StockAssembleCommand(request, idempotencyKey), cancellationToken));

    private static async Task<Ok<Guid>> DisassembleStockAsync(
        StockAssemblyDto request,
        [FromHeader(Name = IdempotencyEndpoints.KeyHeaderName)] Guid? idempotencyKey,
        ICommandHandler<StockDisassembleCommand, Guid> handler,
        CancellationToken cancellationToken)
        => TypedResults.Ok(await handler.HandleAsync(new StockDisassembleCommand(request, idempotencyKey), cancellationToken));
}

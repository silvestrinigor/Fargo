using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Stock;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Stock;
using Fargo.Application.Queries.Stock;
using Fargo.Core.Events;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Fargo.RestApi.Endpoints;

/// <remarks>
/// The stock of event-tracked articles, which belongs to the container that holds it. The POST endpoints record
/// event-tracked stock; entity-tracked items record theirs through the item endpoints.
/// </remarks>
public static class StockEventEndpoints
{
    private const string StockRules =
        " Only for event-tracked articles: entity-tracked stock is recorded through its items, under /items."
        + " The event belongs to the container, so reading it needs access to the container."
        + " An event dated (occurredAt) before the stock history horizon of the article, the cutoff of event retention, is rejected with 400."
        + " Send an Idempotency-Key header (a GUID) to make the request safe to retry: a retry with the same key returns the first result instead of recording again.";

    private const string CapacityRules =
        " Set enforceMaxMass to reject the request when the container would exceed its maximum mass (quantity times the article's mass; articles without a mass count as zero),"
        + " and enforceMaxVolume to reject it when it would exceed its maximum volume (quantity times the article's volume). Both are off by default.";

    public static void MapStockEventEndpoints(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapAuthenticatedGroup("StockEvents", "/stock-events");

        group.MapGet("/", GetManyStockEventsAsync)
            .WithName("GetStockEvents")
            .WithSummary("Gets stock events")
            .WithDescription("Retrieves a paginated list of the stock events of every container the caller can access, optionally filtered by container, article, correlation, event type, actor, and time period, oldest first by default, including the total number of matching entries. "
                + "A stock event belongs to a container: containerGuid is the container, and it carries articleGuid, quantity and stockEffect, the increase or decrease of the container's own stock, nested containers not included. It names no other container and no item. A move is a StockMovedTo of the origin and a StockMovedFrom of the destination; the two, the events of a kit assembly, and an entity item's item event with the stock events of its containers share a correlationGuid: filter by it to see the events of one operation that the caller can access. Entity items count as a quantity of 1, and their stock events are history only. When event retention is set, older stock events of event-tracked articles are replaced by StockOpeningBalance events with the system actor. "
                + "Events at the same instant list a stock decrease before an increase. Use sort to order the list: occurredat, stockeventtype or containerguid, prefixed with - for descending. Events belong to their container and are deleted with it. Requires the ReadItemEvents permission.")
            .Produces<PagedResult<StockEventDto>>(StatusCodes.Status200OK);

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
            .WithDescription("Records quantity of the event-tracked article moving from one container to another, which can be nested inside the first: a StockMovedTo event of the origin and a StockMovedFrom event of the destination, saved together with one correlation. Needs access to both containers. Returns the correlation guid; list both events with GET /stock-events?correlationGuid=. Capacity flags apply to the destination. Requires the CreateItem permission." + StockRules + CapacityRules)
            .Produces<Guid>(StatusCodes.Status200OK)
            .ProducesIdempotencyErrors();

        group.MapPost("/lost", MarkStockLostAsync)
            .WithName("MarkStockLost")
            .WithSummary("Marks event-tracked stock lost in a container")
            .WithDescription("Records quantity of the event-tracked article lost in the container as a StockLost event. It leaves the container's stock like a removal, and can come back with POST /stock-events/found. Returns the identifier of the event. Requires the MarkItemLost permission." + StockRules)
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

    private static async Task<Ok<PagedResult<StockEventDto>>> GetManyStockEventsAsync(
        Page? page,
        Limit? limit,
        Guid? containerGuid,
        Guid? articleGuid,
        Guid? correlationGuid,
        StockEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<StockEventsQuery, PagedResult<StockEventDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new StockEventsQuery(
            withPagination, containerGuid, articleGuid, eventType, actorGuid, periodStart, periodEnd, sort, correlationGuid);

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

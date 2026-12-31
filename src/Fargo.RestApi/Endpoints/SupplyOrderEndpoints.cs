using Fargo.Application.Abstractions;
using Fargo.Application.Commands.SupplyOrders;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.SupplyOrders;
using Fargo.Application.Queries.SupplyOrders;
using Fargo.Core.Entities.SupplyOrders;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using UnitsNet;

namespace Fargo.RestApi.Endpoints;

public static class SupplyOrderEndpoints
{
    public static void MapSupplyOrderEndpoints(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapSupplyOrderGroup();

        group.MapGet("/{supplyOrderGuid:guid}", GetSingleSupplyOrder)
            .WithName("GetSupplyOrder")
            .WithSummary("Gets a single supply order")
            .WithDescription("Retrieves a single supply order, including its lines and receiving container, by its unique identifier.")
            .Produces<SupplyOrderDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/", GetManySupplyOrders)
            .WithName("GetSupplyOrders")
            .WithSummary("Gets multiple supply orders")
            .WithDescription("Retrieves a paginated list of supply orders, optionally filtered by status and a case-insensitive search over the reference and description.")
            .Produces<PagedResult<SupplyOrderSummaryDto>>(StatusCodes.Status200OK);

        group.MapGet("/{supplyOrderGuid:guid}/receipts", GetSupplyOrderReceipts)
            .WithName("GetSupplyOrderReceipts")
            .WithSummary("Gets the receipts of a supply order")
            .WithDescription("Retrieves the receiving operations recorded against the order, oldest first. Each receipt lists what was taken in, when, by whom and into which container, and for entity-tracked articles the identifiers of the items it created.")
            .Produces<IReadOnlyCollection<SupplyOrderReceiptDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateSupplyOrder)
            .WithName("CreateSupplyOrder")
            .WithSummary("Creates a supply order")
            .WithDescription("Creates a new draft supply order with optional lines, receiving container, and partitions. The order needs a receiving container before it can be placed. Returns the generated identifier.")
            .Produces<Guid>(StatusCodes.Status201Created);

        group.MapPost("/{supplyOrderGuid:guid}/lines/{articleGuid:guid}", AddSupplyOrderLine)
            .WithName("AddSupplyOrderLine")
            .WithSummary("Adds a line to a draft supply order")
            .WithDescription("Adds a line for the given article and ordered quantity. Only valid while the order is a draft.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPatch("/{supplyOrderGuid:guid}/lines/{articleGuid:guid}", ChangeSupplyOrderLineQuantity)
            .WithName("ChangeSupplyOrderLineQuantity")
            .WithSummary("Changes a draft supply order line quantity")
            .WithDescription("Changes the ordered quantity of a line. Only valid while the order is a draft.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapDelete("/{supplyOrderGuid:guid}/lines/{articleGuid:guid}", RemoveSupplyOrderLine)
            .WithName("RemoveSupplyOrderLine")
            .WithSummary("Removes a line from a draft supply order")
            .WithDescription("Removes the line for the given article. Only valid while the order is a draft.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPut("/{supplyOrderGuid:guid}/receiving-container", SetSupplyOrderReceivingContainer)
            .WithName("SetSupplyOrderReceivingContainer")
            .WithSummary("Sets the receiving container of a draft supply order")
            .WithDescription("Sets or clears the container into which goods are received. A null container clears it. The order cannot be placed without a receiving container, because event-tracked stock always lives in a container. Only valid while the order is a draft.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPost("/{supplyOrderGuid:guid}/place", PlaceSupplyOrder)
            .WithName("PlaceSupplyOrder")
            .WithSummary("Places a supply order")
            .WithDescription("Commits a draft supply order, freezing its lines. Requires at least one line.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPost("/{supplyOrderGuid:guid}/receive", ReceiveSupplyOrder)
            .WithName("ReceiveSupplyOrder")
            .WithSummary("Receives goods against a supply order")
            .WithDescription("Receives the given quantities, effecting the stock change into the order's receiving container and advancing the order's received quantities and status. Over-receipt is permitted, and a received order accepts further receipts, so a retried request would be counted again. Send an Idempotency-Key header (a GUID) to make the request safe to retry: a retry with the same key does nothing and returns the first result. Use a new key for a different receipt. A container's maximum mass is not enforced by default: set enforceMaxMass to true to reject the request when the destination container would exceed it (each item counts as its article's mass, a moved container with everything inside it, event-tracked stock as quantity times unit mass; articles without a mass count as zero). The maximum volume is not enforced by default either: set enforceMaxVolume to true to reject the request when the volumes of what is directly inside the destination container would exceed it (the volume of an article is its three dimensions multiplied, stock is not stacked, a moved container takes its own volume only, event-tracked stock counts as quantity times volume, and articles without a volume count as zero).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesIdempotencyErrors();

        group.MapPost("/{supplyOrderGuid:guid}/cancel", CancelSupplyOrder)
            .WithName("CancelSupplyOrder")
            .WithSummary("Cancels a supply order")
            .WithDescription("Cancels the supply order. Not allowed once the order is received, closed, or already cancelled.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPost("/{supplyOrderGuid:guid}/close", CloseSupplyOrder)
            .WithName("CloseSupplyOrder")
            .WithSummary("Closes a supply order")
            .WithDescription("Finalizes the supply order. Allowed once at least some goods have been received.")
            .Produces(StatusCodes.Status204NoContent);
    }

    private static RouteGroupBuilder MapSupplyOrderGroup(this IEndpointRouteBuilder builder)
        => builder.MapAuthenticatedGroup("SupplyOrders", "/supply-orders");

    private static async Task<Results<Ok<SupplyOrderDto>, NotFound>> GetSingleSupplyOrder(
        Guid supplyOrderGuid,
        IQueryHandler<SupplyOrderSingleQuery, SupplyOrderDto?> handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(new SupplyOrderSingleQuery(supplyOrderGuid), cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    private static async Task<Results<Ok<IReadOnlyCollection<SupplyOrderReceiptDto>>, NotFound>> GetSupplyOrderReceipts(
        Guid supplyOrderGuid,
        IQueryHandler<SupplyOrderReceiptsQuery, IReadOnlyCollection<SupplyOrderReceiptDto>?> handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(new SupplyOrderReceiptsQuery(supplyOrderGuid), cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    private static async Task<Ok<PagedResult<SupplyOrderSummaryDto>>> GetManySupplyOrders(
        Page? page,
        Limit? limit,
        SupplyOrderStatus? status,
        string? search,
        Guid[]? guids,
        IQueryHandler<SupplyOrdersQuery, PagedResult<SupplyOrderSummaryDto>> handler,
        CancellationToken cancellationToken)
    {
        var pagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new SupplyOrdersQuery(pagination, status, Search: search, Guids: guids);

        var response = await handler.HandleAsync(query, cancellationToken);

        return TypedResults.Ok(response);
    }

    private static async Task<Created<Guid>> CreateSupplyOrder(
        SupplyOrderCreateDto request,
        HttpRequest httpRequest,
        ICommandHandler<SupplyOrderCreateCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(new SupplyOrderCreateCommand(request), cancellationToken);

        return httpRequest.CreatedChild(response, response);
    }

    public sealed record SupplyOrderLineQuantityRequest(Scalar OrderedQuantity);

    private static async Task<NoContent> AddSupplyOrderLine(
        Guid supplyOrderGuid,
        Guid articleGuid,
        SupplyOrderLineQuantityRequest request,
        ICommandHandler<SupplyOrderAddLineCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(
            new SupplyOrderAddLineCommand(supplyOrderGuid, articleGuid, request.OrderedQuantity),
            cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> ChangeSupplyOrderLineQuantity(
        Guid supplyOrderGuid,
        Guid articleGuid,
        SupplyOrderLineQuantityRequest request,
        ICommandHandler<SupplyOrderChangeLineQuantityCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(
            new SupplyOrderChangeLineQuantityCommand(supplyOrderGuid, articleGuid, request.OrderedQuantity),
            cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> RemoveSupplyOrderLine(
        Guid supplyOrderGuid,
        Guid articleGuid,
        ICommandHandler<SupplyOrderRemoveLineCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(
            new SupplyOrderRemoveLineCommand(supplyOrderGuid, articleGuid),
            cancellationToken);

        return TypedResults.NoContent();
    }

    public sealed record SupplyOrderReceivingContainerRequest(Guid? ReceivingContainerGuid);

    private static async Task<NoContent> SetSupplyOrderReceivingContainer(
        Guid supplyOrderGuid,
        SupplyOrderReceivingContainerRequest request,
        ICommandHandler<SupplyOrderSetReceivingContainerCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(
            new SupplyOrderSetReceivingContainerCommand(supplyOrderGuid, request.ReceivingContainerGuid),
            cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> PlaceSupplyOrder(
        Guid supplyOrderGuid,
        ICommandHandler<SupplyOrderPlaceCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SupplyOrderPlaceCommand(supplyOrderGuid), cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> ReceiveSupplyOrder(
        Guid supplyOrderGuid,
        SupplyOrderReceiveDto request,
        [FromHeader(Name = IdempotencyEndpoints.KeyHeaderName)] Guid? idempotencyKey,
        ICommandHandler<SupplyOrderReceiveCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SupplyOrderReceiveCommand(supplyOrderGuid, request, idempotencyKey), cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> CancelSupplyOrder(
        Guid supplyOrderGuid,
        ICommandHandler<SupplyOrderCancelCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SupplyOrderCancelCommand(supplyOrderGuid), cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> CloseSupplyOrder(
        Guid supplyOrderGuid,
        ICommandHandler<SupplyOrderCloseCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SupplyOrderCloseCommand(supplyOrderGuid), cancellationToken);

        return TypedResults.NoContent();
    }
}

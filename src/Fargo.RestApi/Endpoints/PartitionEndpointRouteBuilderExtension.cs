using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Partitions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos;
using Fargo.Application.Dtos.Partitions;
using Fargo.Application.Queries.Partitions;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

public static class PartitionEndpointRouteBuilderExtension
{
    public static void MapFargoPartition(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapPartitionGroup();

        group.MapGetPartitionByGuid();

        group.MapGetPartitions();

        group.MapCreatePartition();

        group.MapUpdatePartition();

        group.MapSetPartitionParent();

        group.MapDeletePartition();
    }

    private static RouteGroupBuilder MapPartitionGroup(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("Partitions", "/partitions")
        .RequireAuthorization()
        .WithTags("Partitions")
        .RequireRateLimiting("general-authenticated");

        return group;
    }

    #region Get Single

    private static IEndpointRouteBuilder MapGetPartitionByGuid(this IEndpointRouteBuilder builder)
    {
        builder.MapGet("/{partitionGuid:guid}", GetSinglePartition)
            .WithName("GetPartition")
            .WithSummary("Gets a single partition")
            .WithDescription("Retrieves a single partition by its unique identifier.")
            .Produces<PartitionDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound
        );

        return builder;
    }

    private static async Task<Results<Ok<PartitionDto>, NotFound>> GetSinglePartition(
        Guid partitionGuid,
        IQueryHandler<PartitionSingleQuery, PartitionDto?> handler,
        CancellationToken cancellationToken)
    {
        var query = new PartitionSingleQuery(partitionGuid);

        var response = await handler.HandleAsync(query, cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    #endregion Get Single

    #region Get Many

    private static IEndpointRouteBuilder MapGetPartitions(this IEndpointRouteBuilder builder)
    {
        builder.MapGet("/", GetManyPartition)
            .WithName("GetPartitions")
            .WithSummary("Gets multiple partitions")
            .WithDescription("Retrieves a paginated list of partitions, including the total number of matching entries.")
            .Produces<PagedResult<PartitionDto>>(StatusCodes.Status200OK);

        return builder;
    }

    private static async Task<Ok<PagedResult<PartitionDto>>> GetManyPartition(
        Page? page,
        Limit? limit,
        Guid[]? childOfAnyOfThesePartitions,
        Sort? sort,
        string? search,
        IQueryHandler<PartitionsQuery, PagedResult<PartitionDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(
            page ?? Page.FirstPage,
            limit ?? Limit.MaxLimit);

        var query = new PartitionsQuery(
            withPagination,
            childOfAnyOfThesePartitions,
            sort,
            search);

        var response = await handler.HandleAsync(query, cancellationToken);

        return TypedResults.Ok(response);
    }

    #endregion Get Many

    #region Create

    private static IEndpointRouteBuilder MapCreatePartition(this IEndpointRouteBuilder builder)
    {
        builder.MapPost("/", CreatePartition)
            .WithName("CreatePartition")
            .WithSummary("Creates a new partition")
            .WithDescription("Creates a new partition under an parent. Returns the generated identifier.")
            .Produces<Guid>(StatusCodes.Status201Created);

        return builder;
    }

    private static async Task<Created<Guid>> CreatePartition(
        PartitionCreateDto request,
        HttpRequest httpRequest,
        ICommandHandler<PartitionCreateCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var command = new PartitionCreateCommand(request);

        var response = await handler.HandleAsync(command, cancellationToken);

        return httpRequest.CreatedChild(response, response);
    }

    #endregion Create

    #region Update

    private static IEndpointRouteBuilder MapUpdatePartition(this IEndpointRouteBuilder builder)
    {
        builder.MapPatch("/{partitionGuid:guid}", UpdatePartition)
            .WithName("UpdatePartition")
            .WithSummary("Updates an existing partition")
            .WithDescription("Updates the name and description of a partition. Use the parent endpoint to move it.")
            .Produces(StatusCodes.Status204NoContent);

        return builder;
    }

    private static async Task<NoContent> UpdatePartition(
        Guid partitionGuid,
        PartitionUpdateDto request,
        ICommandHandler<PartitionUpdateCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new PartitionUpdateCommand(partitionGuid, request);

        await handler.HandleAsync(command, cancellationToken);

        return TypedResults.NoContent();
    }

    #endregion Update

    #region Set parent

    private static IEndpointRouteBuilder MapSetPartitionParent(this IEndpointRouteBuilder builder)
    {
        builder.MapPut("/{partitionGuid:guid}/parent", SetPartitionParent)
            .WithName("SetPartitionParent")
            .WithSummary("Moves a partition under another parent")
            .WithDescription("Sets the parent of the partition, which changes who can access it. Rejects a move that would create a cycle. A partition always has a parent, so there is no way to clear it. Setting the parent the partition already has does nothing. Requires the ChangePartitionParent permission, which is separate from the edit permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return builder;
    }

    private static async Task<NoContent> SetPartitionParent(
        Guid partitionGuid,
        ParentPartitionDto request,
        ICommandHandler<PartitionSetParentCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new PartitionSetParentCommand(partitionGuid, request.ParentPartitionGuid), cancellationToken);

        return TypedResults.NoContent();
    }
    #endregion Set parent

    #region Delete

    private static IEndpointRouteBuilder MapDeletePartition(this IEndpointRouteBuilder builder)
    {
        builder.MapDelete("/{partitionGuid:guid}", DeletePartition)
            .WithName("DeletePartition")
            .WithSummary("Deletes a partition")
            .WithDescription("Deletes the specified partition from the system.")
            .Produces(StatusCodes.Status204NoContent);

        return builder;
    }

    private static async Task<NoContent> DeletePartition(
        Guid partitionGuid,
        ICommandHandler<PartitionDeleteCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new PartitionDeleteCommand(partitionGuid);

        await handler.HandleAsync(command, cancellationToken);

        return TypedResults.NoContent();
    }

    #endregion Delete
}

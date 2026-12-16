using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Partitions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos;
using Fargo.Application.Dtos.Partitions;
using Fargo.Application.Queries.Partitions;
using Fargo.Core.Entities;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

public static class PartitionEndpoints
{
    public static void MapPartitionEndpoints(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapAuthenticatedGroup("Partitions", "/partitions");

        group.MapGet("/{partitionGuid:guid}", GetSinglePartition)
            .WithName("GetPartition")
            .WithSummary("Gets a single partition")
            .WithDescription("Retrieves a single partition by its unique identifier.")
            .Produces<PartitionDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound
        );

        group.MapGet("/", GetManyPartition)
            .WithName("GetPartitions")
            .WithSummary("Gets multiple partitions")
            .WithDescription("Retrieves a paginated list of partitions, including the total number of matching entries.")
            .Produces<PagedResult<PartitionDto>>(StatusCodes.Status200OK);

        group.MapGet("/{partitionGuid:guid}/entities", GetPartitionEntities)
            .WithName("GetPartitionEntities")
            .WithSummary("Gets the entities placed in a partition")
            .WithDescription("Retrieves one paginated list of the entities of every kind placed directly in the partition: articles, items, users, user groups, service accounts and supply orders. Entities in child partitions are not listed. Each entry holds only the guid and the kind (EntityType); read the details from the endpoint of that kind, filtering by guids. Users and service accounts are both of kind Actor, so look an actor up in both lists. Partitions are never listed. Kinds the caller has no permission to read are left out. The search is matched the way each kind's own list matches it. Sort by name or type.")
            .Produces<PagedResult<PartitionEntityDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreatePartition)
            .WithName("CreatePartition")
            .WithSummary("Creates a new partition")
            .WithDescription("Creates a new partition under an parent. Returns the generated identifier.")
            .Produces<Guid>(StatusCodes.Status201Created);

        group.MapPatch("/{partitionGuid:guid}", UpdatePartition)
            .WithName("UpdatePartition")
            .WithSummary("Updates an existing partition")
            .WithDescription("Updates the name and description of a partition. Use the parent endpoint to move it.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPut("/{partitionGuid:guid}/parent", SetPartitionParent)
            .WithName("SetPartitionParent")
            .WithSummary("Moves a partition under another parent")
            .WithDescription("Sets the parent of the partition, which changes who can access it. Rejects a move that would create a cycle. A partition always has a parent, so there is no way to clear it. Setting the parent the partition already has does nothing. Requires the ChangePartitionParent permission, which is separate from the edit permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{partitionGuid:guid}", DeletePartition)
            .WithName("DeletePartition")
            .WithSummary("Deletes a partition")
            .WithDescription("Deletes the specified partition from the system.")
            .Produces(StatusCodes.Status204NoContent);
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

    private static async Task<Results<Ok<PagedResult<PartitionEntityDto>>, NotFound>> GetPartitionEntities(
        Guid partitionGuid,
        Page? page,
        Limit? limit,
        EntityType[]? types,
        Sort? sort,
        string? search,
        IQueryHandler<PartitionEntitiesQuery, PagedResult<PartitionEntityDto>?> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(
            page ?? Page.FirstPage,
            limit ?? Limit.MaxLimit);

        var query = new PartitionEntitiesQuery(partitionGuid, withPagination, types, sort, search);

        var response = await handler.HandleAsync(query, cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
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

    private static async Task<NoContent> SetPartitionParent(
        Guid partitionGuid,
        ParentPartitionDto request,
        ICommandHandler<PartitionSetParentCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new PartitionSetParentCommand(partitionGuid, request.ParentPartitionGuid), cancellationToken);

        return TypedResults.NoContent();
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
}

using Fargo.Application.Abstractions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Entities;
using Fargo.Application.Dtos.Partitions;
using Fargo.Application.Queries.Entities;
using Fargo.Application.Queries.Partitions;
using Fargo.Core.Entities;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

public static class EntityEndpoints
{
    public static void MapEntityEndpoints(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapAuthenticatedGroup("Entities", "/entities");

        group.MapGet("/", GetEntities)
            .WithName("GetEntities")
            .WithSummary("Gets the entities placed in partitions")
            .WithDescription("Retrieves one paginated list of the entities of every kind placed directly in the given partitions: articles, items, users, user groups, service accounts and supply orders. Entities in child partitions are not listed. Pass partitionGuids to list from specific partitions; omit it to list from every partition the caller can access. A requested partition the caller cannot access is left out. Each entry holds only the guid and the kind (EntityType); read the details from the endpoint of that kind, filtering by guids. Users and service accounts are both of kind Actor, so look an actor up in both lists. Partitions are never listed. Kinds the caller has no permission to read are left out. The search is matched the way each kind's own list matches it. Sort by name or type.")
            .Produces<PagedResult<PartitionEntityDto>>(StatusCodes.Status200OK);

        group.MapGet("/{entityGuid:guid}", GetEntity)
            .WithName("GetEntity")
            .WithSummary("Gets the shared information of a single entity")
            .WithDescription("Retrieves the kind-independent information of an entity: its kind, its optional name, its description and the partitions it is placed in. Returns 404 when the entity does not exist or the caller has access to none of its partitions. Read the kind-specific details from the endpoint of that kind.")
            .Produces<EntityDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/by-guids", GetEntitiesByGuids)
            .WithName("GetEntitiesByGuids")
            .WithSummary("Resolves the shared information of many entities by id")
            .WithDescription("Retrieves the kind-independent information of the given entities in one request: kind, optional name, description and partitions. Takes any entity kind, including partitions. Returns only the entities the caller can access (a partition of theirs holds the entity); the rest are left out, so a missing id means hidden, deleted or out of access alike. Use it to resolve many references to their names at once instead of one request per id.")
            .Produces<PagedResult<EntityDto>>(StatusCodes.Status200OK);
    }

    private static async Task<Ok<PagedResult<EntityDto>>> GetEntitiesByGuids(
        Guid[]? guids,
        Page? page,
        Limit? limit,
        IQueryHandler<EntitiesByGuidsQuery, PagedResult<EntityDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(
            page ?? Page.FirstPage,
            limit ?? Limit.MaxLimit);

        var query = new EntitiesByGuidsQuery(guids ?? [], withPagination);

        var response = await handler.HandleAsync(query, cancellationToken);

        return TypedResults.Ok(response);
    }

    private static async Task<Ok<PagedResult<PartitionEntityDto>>> GetEntities(
        Guid[]? partitionGuids,
        Page? page,
        Limit? limit,
        EntityType[]? types,
        Sort? sort,
        string? search,
        IQueryHandler<PartitionEntitiesQuery, PagedResult<PartitionEntityDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(
            page ?? Page.FirstPage,
            limit ?? Limit.MaxLimit);

        var query = new PartitionEntitiesQuery(withPagination, partitionGuids, types, sort, search);

        var response = await handler.HandleAsync(query, cancellationToken);

        return TypedResults.Ok(response);
    }

    private static async Task<Results<Ok<EntityDto>, NotFound>> GetEntity(
        Guid entityGuid,
        IQueryHandler<EntitySingleQuery, EntityDto?> handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(new EntitySingleQuery(entityGuid), cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }
}

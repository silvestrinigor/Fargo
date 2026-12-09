using Fargo.Application.Abstractions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Assemblies;
using Fargo.Application.Queries.Assemblies;
using Fargo.Core.Entities.Assemblies;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

/// <remarks>
/// An assembly is the record of one assemble or disassemble operation. It is created by the article's assemble and
/// disassemble endpoints and is read-only here.
/// </remarks>
public static class AssemblyEndpointRouteBuilderExtension
{
    public static void MapFargoAssembly(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("Assemblies", "/assemblies")
        .RequireAuthorization()
        .WithTags("Assemblies")
        .RequireRateLimiting("general-authenticated");

        group.MapGetAssemblyByGuid();

        group.MapGetAssemblies();
    }

    private static IEndpointRouteBuilder MapGetAssemblyByGuid(this IEndpointRouteBuilder builder)
    {
        builder
        .MapGet("/{assemblyGuid:guid}", GetSingleAssembly)
        .WithName("GetAssembly")
        .WithSummary("Gets a single assembly")
        .WithDescription("Retrieves one assembly or disassembly operation by its identifier. Its stock events carry the same identifier as their operation. Requires the ReadArticleItemEvents permission, and the assembly's article must be accessible to the caller.")
        .Produces<AssemblyDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return builder;
    }

    private static async Task<Results<Ok<AssemblyDto>, NotFound>> GetSingleAssembly(
        Guid assemblyGuid,
        IQueryHandler<AssemblySingleQuery, AssemblyDto?> handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(new AssemblySingleQuery(assemblyGuid), cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    private static IEndpointRouteBuilder MapGetAssemblies(this IEndpointRouteBuilder builder)
    {
        builder
        .MapGet("/", GetManyAssemblies)
        .WithName("GetAssemblies")
        .WithSummary("Gets assemblies")
        .WithDescription("Retrieves a paginated list of the assemblies and disassemblies of the articles the caller can access, optionally filtered by article, direction (Assemble or Disassemble) and time period, oldest first by default, including the total number of matching entries. Use sort to order the list: occurredat, articleguid or direction, prefixed with - for descending. Requires the ReadArticleItemEvents permission.")
        .Produces<PagedResult<AssemblyDto>>(StatusCodes.Status200OK);

        return builder;
    }

    private static async Task<Ok<PagedResult<AssemblyDto>>> GetManyAssemblies(
        Page? page,
        Limit? limit,
        Guid? articleGuid,
        AssemblyDirection? direction,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<AssembliesQuery, PagedResult<AssemblyDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var response = await handler.HandleAsync(
            new AssembliesQuery(withPagination, articleGuid, direction, periodStart, periodEnd, sort), cancellationToken);

        return TypedResults.Ok(response);
    }
}

using Fargo.RestApi.Versioning;
using Fargo.Application.Abstractions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Audits;
using Fargo.Application.Queries.Audits;
using Fargo.Core.Audits;
using Fargo.Core.Entities.Actors;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

public static class AuditLogEndpointRouteBuilderExtension
{
    public static void MapFargoAuditLog(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapAuditLogGroup();

        group.MapGetAuditLog();

        group.MapGetAuditLogs();
    }

    private static RouteGroupBuilder MapAuditLogGroup(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("AuditLogs", "/audit-logs")
        .RequireAuthorization()
        .WithTags("AuditLogs")
        .RequireRateLimiting("general-authenticated");

        return group;
    }

    #region Get Single

    private static IEndpointRouteBuilder MapGetAuditLog(this IEndpointRouteBuilder builder)
    {
        builder
        .MapGet("/{auditLogGuid:guid}", GetSingleAuditLogAsync)
        .WithName("GetAuditLog")
        .WithSummary("Gets a single audit log")
        .WithDescription("Retrieves a single audit log by its unique identifier, including its metadata. Requires the ReadAuditLogs permission; returns 404 when the audit log belongs to an actor the caller cannot access.")
        .Produces<AuditLogDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return builder;
    }

    private static async Task<Results<Ok<AuditLogDto>, NotFound>> GetSingleAuditLogAsync(
        Guid auditLogGuid,
        IQueryHandler<AuditLogSingleQuery, AuditLogDto?> handler,
        CancellationToken cancellationToken)
    {
        var query = new AuditLogSingleQuery(auditLogGuid);

        var response = await handler.HandleAsync(query, cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    #endregion

    #region Get Many

    private static IEndpointRouteBuilder MapGetAuditLogs(this IEndpointRouteBuilder builder)
    {
        builder
        .MapGet("/", GetManyAuditLogAsync)
        .WithName("GetAuditLogs")
        .WithSummary("Gets multiple audit logs")
        .WithDescription("Retrieves a paginated list of audit logs, newest first by default, including the total number of matching entries. Filter by actor, actor type, audit log type (one per command, see the audit-log-types metadata), source type and time period. Use sort to order the list: occurredat, actorguid or auditlogtype, prefixed with - for descending (for example sort=-occurredat). Requires the ReadAuditLogs permission. Audit logs belong to the actor that executed the command, are deleted with that actor, and only those of actors the caller can access are returned.")
        .Produces<PagedResult<AuditLogDto>>(StatusCodes.Status200OK);

        return builder;
    }

    private static async Task<Ok<PagedResult<AuditLogDto>>> GetManyAuditLogAsync(
        Page? page, Limit? limit,
        Guid? actorGuid,
        ActorType? actorType,
        AuditLogType? auditLogType,
        AuditSourceType? sourceType,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<AuditLogsQuery, PagedResult<AuditLogDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new AuditLogsQuery(withPagination, actorGuid, actorType, auditLogType, sourceType, periodStart, periodEnd, sort);

        var response = await handler.HandleAsync(query, cancellationToken);

        return TypedResults.Ok(response);
    }

    #endregion
}

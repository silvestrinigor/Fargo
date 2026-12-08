using Fargo.RestApi.Versioning;
using Fargo.Application.Abstractions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Partitions;
using Fargo.Application.Queries.Partitions;
using Fargo.Core.Events;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

/// <remarks>
/// The history of what happened to partitions: created, edited, parent changed. It
/// belongs to the partition and is deleted with it, so there is no deletion event.
/// </remarks>
public static class PartitionEventEndpointRouteBuilderExtension
{
    public static void MapFargoPartitionEvent(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("PartitionEvents", "/partition-events")
        .RequireAuthorization()
        .WithTags("PartitionEvents")
        .RequireRateLimiting("general-authenticated");

        group
        .MapGet("/", GetManyPartitionEventsAsync)
        .WithName("GetPartitionEvents")
        .WithSummary("Gets partition events")
        .WithDescription("Retrieves a paginated list of partition events (created, edited, parent changed) of every partition the caller can access, optionally filtered by partition, event type, actor, and time period, oldest first by default, including the total number of matching entries. An edit lists the names of the changed fields, never their values. Use sort to order the list: occurredat, partitioneventtype or partitionguid, prefixed with - for descending. Partition events belong to their partition and are deleted with it, so there is no deletion event. Requires the ReadPartitionEvents permission.")
        .Produces<PagedResult<PartitionEventDto>>(StatusCodes.Status200OK);
    }

    private static async Task<Ok<PagedResult<PartitionEventDto>>> GetManyPartitionEventsAsync(
        Page? page,
        Limit? limit,
        Guid? partitionGuid,
        PartitionEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<PartitionEventsQuery, PagedResult<PartitionEventDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new PartitionEventsQuery(withPagination, partitionGuid, eventType, actorGuid, periodStart, periodEnd, sort);

        return TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
    }
}

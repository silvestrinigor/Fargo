using Fargo.Application.Abstractions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.ServiceAccounts;
using Fargo.Application.Queries.ServiceAccounts;
using Fargo.Core.Events;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

/// <remarks>
/// The history of what happened to service accounts: created, edited, activated, deactivated, permissions changed, partitions changed, secret rotated. It
/// belongs to the service account and is deleted with it, so there is no deletion event.
/// </remarks>
public static class ServiceAccountEventEndpointRouteBuilderExtension
{
    public static void MapFargoServiceAccountEvent(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("ServiceAccountEvents", "/service-account-events")
        .RequireAuthorization()
        .WithTags("ServiceAccountEvents")
        .RequireRateLimiting("general-authenticated");

        group
        .MapGet("/", GetManyServiceAccountEventsAsync)
        .WithName("GetServiceAccountEvents")
        .WithSummary("Gets service account events")
        .WithDescription("Retrieves a paginated list of service account events (created, edited, activated, deactivated, permissions changed, partitions changed, secret rotated) of every service account the caller can access, optionally filtered by service account, event type, actor, and time period, oldest first by default, including the total number of matching entries. An edit lists the names of the changed fields, never their values. Use sort to order the list: occurredat, serviceaccounteventtype or serviceaccountguid, prefixed with - for descending. Service account events belong to their service account and are deleted with it, so there is no deletion event. Requires the ReadServiceAccountEvents permission.")
        .Produces<PagedResult<ServiceAccountEventDto>>(StatusCodes.Status200OK);
    }

    private static async Task<Ok<PagedResult<ServiceAccountEventDto>>> GetManyServiceAccountEventsAsync(
        Page? page,
        Limit? limit,
        Guid? serviceAccountGuid,
        ServiceAccountEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<ServiceAccountEventsQuery, PagedResult<ServiceAccountEventDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new ServiceAccountEventsQuery(withPagination, serviceAccountGuid, eventType, actorGuid, periodStart, periodEnd, sort);

        return TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
    }
}

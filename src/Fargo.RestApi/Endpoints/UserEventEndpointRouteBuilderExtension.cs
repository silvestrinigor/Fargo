using Fargo.Application.Abstractions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Users;
using Fargo.Application.Queries.Users;
using Fargo.Core.Events;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

/// <remarks>
/// The history of what happened to users: created, edited, activated, deactivated, permissions changed, user groups changed, partitions changed, password reset, password expiration changed. It
/// belongs to the user and is deleted with it, so there is no deletion event.
/// </remarks>
public static class UserEventEndpointRouteBuilderExtension
{
    public static void MapFargoUserEvent(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("UserEvents", "/user-events")
        .RequireAuthorization()
        .WithTags("UserEvents")
        .RequireRateLimiting("general-authenticated");

        group
        .MapGet("/", GetManyUserEventsAsync)
        .WithName("GetUserEvents")
        .WithSummary("Gets user events")
        .WithDescription("Retrieves a paginated list of user events (created, edited, activated, deactivated, permissions changed, user groups changed, partitions changed, password reset, password expiration changed) of every user the caller can access, optionally filtered by user, event type, actor, and time period, oldest first by default, including the total number of matching entries. An edit lists the names of the changed fields, never their values. Use sort to order the list: occurredat, usereventtype or userguid, prefixed with - for descending. User events belong to their user and are deleted with it, so there is no deletion event. Requires the ReadUserEvents permission.")
        .Produces<PagedResult<UserEventDto>>(StatusCodes.Status200OK);
    }

    private static async Task<Ok<PagedResult<UserEventDto>>> GetManyUserEventsAsync(
        Page? page,
        Limit? limit,
        Guid? userGuid,
        UserEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<UserEventsQuery, PagedResult<UserEventDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new UserEventsQuery(withPagination, userGuid, eventType, actorGuid, periodStart, periodEnd, sort);

        return TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
    }
}

using Fargo.Application.Abstractions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.UserGroups;
using Fargo.Application.Queries.UserGroups;
using Fargo.Core.Events;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

/// <remarks>
/// The history of what happened to user groups: created, edited, activated, deactivated, permissions changed, partitions changed, parent changed. It
/// belongs to the user group and is deleted with it, so there is no deletion event.
/// </remarks>
public static class UserGroupEventEndpointRouteBuilderExtension
{
    public static void MapFargoUserGroupEvent(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("UserGroupEvents", "/user-group-events")
        .RequireAuthorization()
        .WithTags("UserGroupEvents")
        .RequireRateLimiting("general-authenticated");

        group
        .MapGet("/", GetManyUserGroupEventsAsync)
        .WithName("GetUserGroupEvents")
        .WithSummary("Gets user group events")
        .WithDescription("Retrieves a paginated list of user group events (created, edited, activated, deactivated, permissions changed, partitions changed, parent changed) of every user group the caller can access, optionally filtered by user group, event type, actor, and time period, oldest first by default, including the total number of matching entries. An edit lists the names of the changed fields, never their values. Use sort to order the list: occurredat, usergroupeventtype or usergroupguid, prefixed with - for descending. User group events belong to their user group and are deleted with it, so there is no deletion event. Requires the ReadUserGroupEvents permission.")
        .Produces<PagedResult<UserGroupEventDto>>(StatusCodes.Status200OK);
    }

    private static async Task<Ok<PagedResult<UserGroupEventDto>>> GetManyUserGroupEventsAsync(
        Page? page,
        Limit? limit,
        Guid? userGroupGuid,
        UserGroupEventType? eventType,
        Guid? actorGuid,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        Sort? sort,
        IQueryHandler<UserGroupEventsQuery, PagedResult<UserGroupEventDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(page ?? Page.FirstPage, limit ?? Limit.MaxLimit);

        var query = new UserGroupEventsQuery(withPagination, userGroupGuid, eventType, actorGuid, periodStart, periodEnd, sort);

        return TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
    }
}

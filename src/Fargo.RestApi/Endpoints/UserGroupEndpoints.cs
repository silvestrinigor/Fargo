using Fargo.Application.Abstractions;
using Fargo.Application.Commands.UserGroups;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos;
using Fargo.Application.Dtos.UserGroups;
using Fargo.Application.Queries.UserGroups;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

public static class UserGroupEndpoints
{
    public static void MapUserGroupEndpoints(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapAuthenticatedGroup("UserGroups", "/user-groups");

        group.MapGet("/{userGroupGuid:guid}", GetSingleUserGroup)
            .WithName("GetUserGroup")
            .WithSummary("Gets a single user group")
            .WithDescription("Retrieves a single user group by its unique identifier.")
            .Produces<UserGroupDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/", GetManyUserGroup)
            .WithName("GetUserGroups")
            .WithSummary("Gets multiple user groups")
            .WithDescription("Retrieves a paginated list of user groups, including the total number of matching entries. Filter by parentUserGroupGuid for the direct children of one group, by rootsOnly=true for the groups that have no parent (parentUserGroupGuid wins when both are given), or by withoutVisibleParentGroup=true for the groups whose parent is one the caller cannot see.")
            .Produces<PagedResult<UserGroupSummaryDto>>(StatusCodes.Status200OK);

        group.MapPost("/", CreateUserGroup)
            .WithName("CreateUserGroup")
            .WithSummary("Creates a new user group")
            .WithDescription("Creates a new user group with optional partitions and permissions. Returns the generated identifier. Granting permissions requires ChangeUserGroupPermissions, adding partitions or partition access requires ChangeUserGroupPartitions, and setting a parent requires ChangeUserGroupParent.")
            .Produces<Guid>(StatusCodes.Status201Created);

        group.MapPatch("/{userGroupGuid:guid}", UpdateUserGroup)
            .WithName("UpdateUserGroup")
            .WithSummary("Updates part of an existing user group")
            .WithDescription("Updates only the name and description included in the request body; the fields left out keep their value. Use the is-active, permissions, partitions and parent endpoints for the rest.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPut("/{userGroupGuid:guid}/is-active", SetActive)
            .WithName("SetUserGroupActive")
            .WithSummary("Activates or deactivates a user group")
            .WithDescription("Sets whether the user group is active. Requires the ActivateUserGroup permission, which is separate from the edit permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{userGroupGuid:guid}/permissions", SetPermissions)
            .WithName("SetUserGroupPermissions")
            .WithSummary("Grants, denies and clears permissions of a user group")
            .WithDescription("Grants, explicitly denies and clears permissions in one request. At least one permission is required and none may be in more than one list. The caller must hold every permission it changes. Requires the ChangeUserGroupPermissions permission, which is separate from the edit permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{userGroupGuid:guid}/partitions", SetPartitions)
            .WithName("SetUserGroupPartitions")
            .WithSummary("Changes the partitions of a user group")
            .WithDescription("Adds and removes the partitions the group belongs to (membership) and sets or clears the partitions it can access, each with a Read or ReadAndWrite access type and as a grant or an explicit deny, in one request. At least one is required. The caller needs access to every partition it touches. Requires the ChangeUserGroupPartitions permission, which is separate from the edit permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{userGroupGuid:guid}/parent", SetParent)
            .WithName("SetUserGroupParent")
            .WithSummary("Places a user group under a parent")
            .WithDescription("Sets the parent of the group. Members of the group inherit the permissions of the parent and of its ancestors, so the caller must hold all of them. Rejects an assignment that would create a cycle. Setting the parent the group already has does nothing. Requires the ChangeUserGroupParent permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{userGroupGuid:guid}/parent", RemoveParent)
            .WithName("RemoveUserGroupParent")
            .WithSummary("Removes the parent of a user group")
            .WithDescription("Detaches the group from its parent, so its members stop inheriting the permissions of the parent. A group without a parent is left as it is. Requires the ChangeUserGroupParent permission.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{userGroupGuid:guid}", DeleteUserGroup)
            .WithName("DeleteUserGroup")
            .WithSummary("Deletes a user group")
            .WithDescription("Deletes the specified user group from the system.")
            .Produces(StatusCodes.Status204NoContent);
    }

    private static async Task<Results<Ok<UserGroupDto>, NotFound>> GetSingleUserGroup(
        Guid userGroupGuid,
        IQueryHandler<UserGroupSingleQuery, UserGroupDto?> handler,
        CancellationToken cancellationToken
    )
    {
        var query = new UserGroupSingleQuery(userGroupGuid);

        var response = await handler.HandleAsync(query, cancellationToken);

        return response is null ? TypedResults.NotFound() : TypedResults.Ok(response);
    }

    private static async Task<Ok<PagedResult<UserGroupSummaryDto>>> GetManyUserGroup(
        int? page,
        int? limit,
        Guid[]? childOfAnyOfThesePartitions,
        Sort? sort,
        string? search,
        Guid[]? guids,
        Guid? parentUserGroupGuid,
        bool? rootsOnly,
        bool? withoutVisibleParentGroup,
        IQueryHandler<UserGroupsQuery, PagedResult<UserGroupSummaryDto>> handler,
        CancellationToken cancellationToken)
    {
        var withPagination = new Pagination(
            new Page(page ?? Page.FirstPage.Value),
            new Limit(limit ?? Limit.MaxLimit.Value));

        var query = new UserGroupsQuery(
            withPagination,
            childOfAnyOfThesePartitions,
            sort,
            search,
            guids,
            parentUserGroupGuid,
            rootsOnly,
            withoutVisibleParentGroup);

        var response = await handler.HandleAsync(query, cancellationToken);

        return TypedResults.Ok(response);
    }

    private static async Task<Created<Guid>> CreateUserGroup(
        UserGroupCreateDto request,
        HttpRequest httpRequest,
        ICommandHandler<UserGroupCreateCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(new UserGroupCreateCommand(request), cancellationToken);

        return httpRequest.CreatedChild(response, response);
    }

    private static async Task<NoContent> UpdateUserGroup(
        Guid userGroupGuid,
        UserGroupUpdateDto request,
        ICommandHandler<UserGroupUpdateCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new UserGroupUpdateCommand(userGroupGuid, request), cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> SetActive(
        Guid userGroupGuid,
        ActiveStateDto request,
        ICommandHandler<UserGroupSetActiveCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new UserGroupSetActiveCommand(userGroupGuid, request.IsActive), cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> SetPermissions(
        Guid userGroupGuid,
        PermissionsChangeDto request,
        ICommandHandler<UserGroupSetPermissionsCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new UserGroupSetPermissionsCommand(userGroupGuid, request), cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> SetPartitions(
        Guid userGroupGuid,
        PartitionsChangeDto request,
        ICommandHandler<UserGroupSetPartitionsCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new UserGroupSetPartitionsCommand(userGroupGuid, request), cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> SetParent(
        Guid userGroupGuid,
        ParentUserGroupDto request,
        ICommandHandler<UserGroupSetParentCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new UserGroupSetParentCommand(userGroupGuid, request.ParentUserGroupGuid), cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> RemoveParent(
        Guid userGroupGuid,
        ICommandHandler<UserGroupRemoveParentCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new UserGroupRemoveParentCommand(userGroupGuid), cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> DeleteUserGroup(
        Guid userGroupGuid,
        ICommandHandler<UserGroupDeleteCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new UserGroupDeleteCommand(userGroupGuid), cancellationToken);

        return TypedResults.NoContent();
    }
}

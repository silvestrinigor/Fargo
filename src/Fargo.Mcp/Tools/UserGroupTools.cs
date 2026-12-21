using Fargo.Client;
using Fargo.Client.Models;
using Fargo.Mcp.Authentication;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace Fargo.Mcp.Tools;

/// <summary>
/// Group membership of users is managed from the user side (<c>fargo_users_update</c> with
/// <c>userGroupsToAdd</c> / <c>userGroupsToRemove</c>).
/// </summary>
[McpServerToolType]
public static class UserGroupTools
{
    [McpServerTool(Name = "fargo_usergroups_list")]
    [Description("List user groups, optionally paginated and filtered to those under specific partitions.")]
    public static async Task<ListResult<UserGroupSummary>> ListUserGroupsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Page number to retrieve, starting at 1.")] int? page = null,
        [Description("Maximum number of user groups to return per page.")] int? limit = null,
        [Description("Only return user groups that belong to any of these partition GUIDs.")] Guid[]? partitions = null,
        [Description("Case-insensitive text to match against the user group nameid or description.")] string? search = null,
        [Description("Sort field, optionally prefixed with '-' for descending (e.g. nameid, -nameid). Fields: guid, nameid, description, isactive.")] string? sort = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.UserGroups.GetAsync(request =>
        {
            if (page.HasValue)
            {
                request.QueryParameters.Page = page.Value;
            }

            if (limit.HasValue)
            {
                request.QueryParameters.Limit = limit.Value;
            }

            if (partitions is { Length: > 0 })
            {
                request.QueryParameters.ChildOfAnyOfThesePartitions =
                    [.. partitions.Select(g => (Guid?)g)];
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                request.QueryParameters.Search = search;
            }

            if (!string.IsNullOrWhiteSpace(sort))
            {
                request.QueryParameters.Sort = sort;
            }
        }, cancellationToken);

        return ListResult<UserGroupSummary>.From(
            result?.Items?.Select(g => g.ToSummary()).ToArray(),
            result?.TotalCount,
            result?.Page,
            result?.TotalPages,
            result?.HasNextPage,
            result?.Sort);
    }

    [McpServerTool(Name = "fargo_usergroups_get")]
    [Description("Get a single user group by its GUID.")]
    public static async Task<UserGroupSummary?> GetUserGroupAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the user group.")] Guid userGroupGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var group = await client.V1.UserGroups[userGroupGuid].GetAsync(cancellationToken: cancellationToken);

        return group?.ToSummary();
    }

    [McpServerTool(Name = "fargo_usergroups_create")]
    [Description("Create a new user group, optionally nested under a parent group. Returns the GUID of the created user group.")]
    public static async Task<Guid?> CreateUserGroupAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Unique name (nameid) of the user group.")] string nameid,
        [Description("Optional description of the user group.")] string? description = null,
        [Description("Whether the group is active. Defaults to the server default (active).")] bool? isActive = null,
        [Description("GUID of the parent user group, if this group should be nested. Requires the ChangeUserGroupParent permission, and the caller must hold the permissions of the parent and its ancestors.")] Guid? parentUserGroup = null,
        [Description("Permissions to grant the group; requires the ChangeUserGroupPermissions permission. " + ToolInput.PermissionCodes)] int[]? permissionsToAdd = null,
        [Description("GUIDs of the partitions the group belongs to (its membership). Requires the ChangeUserGroupPartitions permission.")] Guid[]? partitionsToAdd = null,
        [Description("GUIDs of the partitions the group is granted access to. Requires the ChangeUserGroupPartitions permission.")] Guid[]? partitionAccessesToAdd = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new UserGroupCreateDto
        {
            Nameid = nameid,
            Description = description,
            ParentUserGroup = parentUserGroup,
            PermissionsToAdd = ToolInput.ToIntList(permissionsToAdd),
            PartitionsToAdd = ToolInput.ToGuidList(partitionsToAdd),
            PartitionAccessesToAdd = ToolInput.ToGuidList(partitionAccessesToAdd)
        };

        return await client.V1.UserGroups.PostAsync(body, cancellationToken: cancellationToken);
    }

    [McpServerTool(Name = "fargo_usergroups_update")]
    [Description("Update the name or description of an existing user group. Only the supplied fields are changed; omitted fields are left as-is. Activation, permissions, partitions and the parent group have their own tools.")]
    public static async Task<string> UpdateUserGroupAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the user group to update.")] Guid userGroupGuid,
        [Description("The new name (nameid).")] string? nameid = null,
        [Description("The new description.")] string? description = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new UserGroupUpdateDto
        {
            Nameid = nameid,
            Description = description
        };

        await client.V1.UserGroups[userGroupGuid].PatchAsync(body, cancellationToken: cancellationToken);

        return $"User group '{userGroupGuid}' updated.";
    }

    [McpServerTool(Name = "fargo_usergroups_set_partitions")]
    [Description("Change the partitions of a user group in one request: the partitions it belongs to (membership) and the partitions it can access, each granted Read or ReadAndWrite or explicitly denied. At least one list is required. The caller needs access to every partition it touches. Requires the ChangeUserGroupPartitions permission, which is separate from the permission to update.")]
    public static async Task<string> SetUserGroupPartitionsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the a user group.")] Guid userGroupGuid,
        [Description("GUIDs of partitions to add to the membership.")] Guid[]? partitionsToAdd = null,
        [Description("GUIDs of partitions to remove from the membership.")] Guid[]? partitionsToRemove = null,
        [Description("GUIDs of partitions to grant read-only access to.")] Guid[]? partitionsToGrantRead = null,
        [Description("GUIDs of partitions to grant read and write access to.")] Guid[]? partitionsToGrantWrite = null,
        [Description("GUIDs of partitions to explicitly deny access to.")] Guid[]? partitionsToDenyAccess = null,
        [Description("GUIDs of partitions to clear the access record of.")] Guid[]? partitionAccessesToRemove = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new PartitionsChangeDto
        {
            PartitionsToAdd = ToolInput.ToGuidList(partitionsToAdd),
            PartitionsToRemove = ToolInput.ToGuidList(partitionsToRemove),
            PartitionAccessesToSet = ToolInput.ToAccessChanges(partitionsToGrantRead, partitionsToGrantWrite, partitionsToDenyAccess),
            PartitionAccessesToRemove = ToolInput.ToGuidList(partitionAccessesToRemove)
        };

        await client.V1.UserGroups[userGroupGuid].Partitions.PutAsync(body, cancellationToken: cancellationToken);

        return $"User group '{userGroupGuid}' partitions updated.";
    }

    [McpServerTool(Name = "fargo_usergroups_set_parent")]
    [Description("Place a user group under a parent group. Members of the group inherit the permissions of the parent and of its ancestors, so the caller must hold all of them. Rejects an assignment that would create a cycle. Requires the ChangeUserGroupParent permission, which is separate from the permission to update.")]
    public static async Task<string> SetUserGroupParentAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the user group.")] Guid userGroupGuid,
        [Description("The GUID of the new parent user group.")] Guid parentUserGroupGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.UserGroups[userGroupGuid].Parent.PutAsync(
            new ParentUserGroupDto { ParentUserGroupGuid = parentUserGroupGuid },
            cancellationToken: cancellationToken);

        return $"User group '{userGroupGuid}' placed under '{parentUserGroupGuid}'.";
    }

    [McpServerTool(Name = "fargo_usergroups_remove_parent")]
    [Description("Detach a user group from its parent, so its members stop inheriting the parent's permissions. A group without a parent is left as it is. Requires the ChangeUserGroupParent permission.")]
    public static async Task<string> RemoveUserGroupParentAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the user group.")] Guid userGroupGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.UserGroups[userGroupGuid].Parent.DeleteAsync(cancellationToken: cancellationToken);

        return $"User group '{userGroupGuid}' detached from its parent.";
    }

    [McpServerTool(Name = "fargo_usergroups_set_permissions")]
    [Description("Grant, explicitly deny and clear permissions of a user group in one request. At least one list is required and none may be in more than one. The caller must hold every permission it changes. Requires the ChangeUserGroupPermissions permission, which is separate from the permission to update.")]
    public static async Task<string> SetUserGroupPermissionsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the user group.")] Guid userGroupGuid,
        [Description("Permissions to grant. " + ToolInput.PermissionCodes)] int[]? permissionsToGrant = null,
        [Description("Permissions to explicitly deny (same codes as permissionsToGrant).")] int[]? permissionsToDeny = null,
        [Description("Permissions to clear (same codes as permissionsToGrant).")] int[]? permissionsToRemove = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new PermissionsChangeDto
        {
            PermissionsToGrant = ToolInput.ToIntList(permissionsToGrant),
            PermissionsToDeny = ToolInput.ToIntList(permissionsToDeny),
            PermissionsToRemove = ToolInput.ToIntList(permissionsToRemove)
        };

        await client.V1.UserGroups[userGroupGuid].Permissions.PutAsync(body, cancellationToken: cancellationToken);

        return $"User group '{userGroupGuid}' permissions updated.";
    }

    [McpServerTool(Name = "fargo_usergroups_set_active")]
    [Description("Activate or deactivate a user group. Requires the ActivateUserGroup permission, which is separate from the permission to update.")]
    public static async Task<string> SetUserGroupActiveAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the user group.")] Guid userGroupGuid,
        [Description("true to activate, false to deactivate.")] bool isActive,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.UserGroups[userGroupGuid].IsActive.PutAsync(
            new ActiveStateDto { IsActive = isActive },
            cancellationToken: cancellationToken);

        return $"User group '{userGroupGuid}' {(isActive ? "activated" : "deactivated")}.";
    }

    [McpServerTool(Name = "fargo_usergroups_delete")]
    [Description("Delete a user group by its GUID. This cannot be undone.")]
    public static async Task<string> DeleteUserGroupAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the user group to delete.")] Guid userGroupGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.UserGroups[userGroupGuid].DeleteAsync(cancellationToken: cancellationToken);

        return $"User group '{userGroupGuid}' deleted.";
    }

    [McpServerTool(Name = "fargo_user_group_events_list")]
    [Description("List user group events: the history of what happened to user groups (created, edited, activated, deactivated, permissions changed, partitions changed, parent changed), optionally filtered by user group, event type, actor, and time period. An edit lists the names of the changed fields, never their values. Each event carries the GUID of the actor that caused it (the system actor when no user or service account did). The events belong to their group and are deleted with it, so there is no deletion event. Requires the ReadUserGroupEvents permission; only events of user groups accessible to the caller are returned.")]
    public static async Task<ListResult<UserGroupEventSummary>> ListUserGroupEventsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Only return events of this user group GUID.")] Guid? userGroupGuid = null,
        [Description("Only return events of this type id (see fargo_metadata_get, catalog 'user-group-event-types').")] int? eventType = null,
        [Description("Only return events caused by this actor GUID. Events keep the actor GUID after the actor is deleted.")] Guid? actorGuid = null,
        [Description("Only return events that occurred at or after this instant (ISO 8601 UTC).")] DateTimeOffset? periodStart = null,
        [Description("Only return events that occurred at or before this instant (ISO 8601 UTC).")] DateTimeOffset? periodEnd = null,
        [Description("Page number to retrieve, starting at 1.")] int? page = null,
        [Description("Maximum number of events to return per page.")] int? limit = null,
        [Description("Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, usergroupeventtype, usergroupguid. Default: occurredat.")] string? sort = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.UserGroupEvents.GetAsync(request =>
        {
            if (userGroupGuid.HasValue)
            {
                request.QueryParameters.UserGroupGuid = userGroupGuid.Value;
            }

            if (eventType.HasValue)
            {
                request.QueryParameters.EventType = eventType.Value;
            }

            if (actorGuid.HasValue)
            {
                request.QueryParameters.ActorGuid = actorGuid.Value;
            }

            if (periodStart.HasValue)
            {
                request.QueryParameters.PeriodStart = periodStart.Value;
            }

            if (periodEnd.HasValue)
            {
                request.QueryParameters.PeriodEnd = periodEnd.Value;
            }

            if (page.HasValue)
            {
                request.QueryParameters.Page = page.Value;
            }

            if (limit.HasValue)
            {
                request.QueryParameters.Limit = limit.Value;
            }

            if (!string.IsNullOrWhiteSpace(sort))
            {
                request.QueryParameters.Sort = sort;
            }
        }, cancellationToken);

        return ListResult<UserGroupEventSummary>.From(
            result?.Items?.Select(e => e.ToSummary()).ToArray(),
            result?.TotalCount,
            result?.Page,
            result?.TotalPages,
            result?.HasNextPage,
            result?.Sort);
    }
}

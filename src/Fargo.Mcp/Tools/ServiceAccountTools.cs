using Fargo.Client;
using Fargo.Client.Models;
using Fargo.Mcp.Authentication;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace Fargo.Mcp.Tools;

/// <summary>
/// Creating an account and rotating its secret return the new client secret ONCE in the tool result (the
/// server never stores or re-reveals it). That secret therefore passes through the model's context and the
/// MCP client's logs, so these tools should only be approved for trusted sessions. List and get never return
/// secrets.
/// </summary>
[McpServerToolType]
public static class ServiceAccountTools
{
    [McpServerTool(Name = "fargo_serviceaccounts_list")]
    [Description("List service accounts (machine identities), optionally paginated. Secrets are never returned.")]
    public static async Task<ListResult<ServiceAccountSummary>> ListServiceAccountsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Page number to retrieve, starting at 1.")] int? page = null,
        [Description("Maximum number of service accounts to return per page.")] int? limit = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.ServiceAccounts.GetAsync(request =>
        {
            if (page.HasValue)
            {
                request.QueryParameters.Page = page.Value;
            }

            if (limit.HasValue)
            {
                request.QueryParameters.Limit = limit.Value;
            }
        }, cancellationToken);

        return ListResult<ServiceAccountSummary>.From(
            result?.Items?.Select(a => a.ToSummary()).ToArray(),
            result?.TotalCount,
            result?.Page,
            result?.TotalPages,
            result?.HasNextPage,
            result?.Sort);
    }

    [McpServerTool(Name = "fargo_serviceaccounts_get")]
    [Description("Get a single service account by its GUID. The secret is never returned.")]
    public static async Task<ServiceAccountSummary?> GetServiceAccountAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the service account.")] Guid serviceAccountGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var account = await client.V1.ServiceAccounts[serviceAccountGuid].GetAsync(cancellationToken: cancellationToken);

        return account?.ToSummary();
    }

    [McpServerTool(Name = "fargo_serviceaccounts_create")]
    [Description("Create a new service account. The generated client secret is returned EXACTLY ONCE in this result and cannot be retrieved later (only rotated), so hand it to the user to store securely.")]
    public static async Task<ServiceAccountCreatedSummary> CreateServiceAccountAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Unique client identifier (nameid format) of the service account.")] string clientId,
        [Description("Optional human-readable description.")] string? description = null,
        [Description("Whether the account is active. Defaults to true.")] bool isActive = true,
        [Description("Permissions to grant; requires the ChangeServiceAccountPermissions permission. " + ToolInput.PermissionCodes)] int[]? permissionsToAdd = null,
        [Description("GUIDs of the partitions the account belongs to (its membership / scope). Requires the ChangeServiceAccountPartitions permission.")] Guid[]? partitionsToAdd = null,
        [Description("GUIDs of the partitions the account is granted access to. Requires the ChangeServiceAccountPartitions permission.")] Guid[]? partitionAccessesToAdd = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ServiceAccountCreateDto
        {
            ClientId = clientId,
            Description = description,
            IsActive = isActive,
            PermissionsToAdd = ToolInput.ToIntList(permissionsToAdd),
            PartitionsToAdd = ToolInput.ToGuidList(partitionsToAdd),
            PartitionAccessesToAdd = ToolInput.ToGuidList(partitionAccessesToAdd)
        };

        var created = await client.V1.ServiceAccounts.PostAsync(body, cancellationToken: cancellationToken);

        return created?.ToCreatedSummary()
            ?? throw new InvalidOperationException("The server returned no content for the created service account.");
    }

    [McpServerTool(Name = "fargo_serviceaccounts_update")]
    [Description("Update the description of an existing service account. Activation, permissions and partitions have their own tools.")]
    public static async Task<string> UpdateServiceAccountAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the service account to update.")] Guid serviceAccountGuid,
        [Description("The new description.")] string? description = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ServiceAccountUpdateDto
        {
            Description = description
        };

        await client.V1.ServiceAccounts[serviceAccountGuid].PatchAsync(body, cancellationToken: cancellationToken);

        return $"Service account '{serviceAccountGuid}' updated.";
    }

    [McpServerTool(Name = "fargo_serviceaccounts_set_partitions")]
    [Description("Change the partitions of a service account in one request: the partitions it belongs to (membership) and the partitions it can access, each granted Read or ReadAndWrite or explicitly denied. At least one list is required. The caller needs access to every partition it touches. Requires the ChangeServiceAccountPartitions permission, which is separate from the permission to update.")]
    public static async Task<string> SetServiceAccountPartitionsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the a service account.")] Guid serviceAccountGuid,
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

        await client.V1.ServiceAccounts[serviceAccountGuid].Partitions.PutAsync(body, cancellationToken: cancellationToken);

        return $"Service account '{serviceAccountGuid}' partitions updated.";
    }

    [McpServerTool(Name = "fargo_serviceaccounts_set_permissions")]
    [Description("Grant, explicitly deny and clear permissions of a service account in one request. At least one list is required and none may be in more than one. The caller must hold every permission it changes. The caller cannot change its own permissions. Requires the ChangeServiceAccountPermissions permission, which is separate from the permission to update.")]
    public static async Task<string> SetServiceAccountPermissionsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the service account.")] Guid serviceAccountGuid,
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

        await client.V1.ServiceAccounts[serviceAccountGuid].Permissions.PutAsync(body, cancellationToken: cancellationToken);

        return $"Service account '{serviceAccountGuid}' permissions updated.";
    }

    [McpServerTool(Name = "fargo_serviceaccounts_set_active")]
    [Description("Activate or deactivate a service account. Requires the ActivateServiceAccount permission, which is separate from the permission to update.")]
    public static async Task<string> SetServiceAccountActiveAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the service account.")] Guid serviceAccountGuid,
        [Description("true to activate, false to deactivate.")] bool isActive,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.ServiceAccounts[serviceAccountGuid].IsActive.PutAsync(
            new ActiveStateDto { IsActive = isActive },
            cancellationToken: cancellationToken);

        return $"Service account '{serviceAccountGuid}' {(isActive ? "activated" : "deactivated")}.";
    }

    [McpServerTool(Name = "fargo_serviceaccounts_rotate_secret")]
    [Description("Rotate a service account's secret. The old secret stops working immediately. The new secret is returned EXACTLY ONCE in this result and cannot be retrieved later, so hand it to the user to store securely. Requires the RotateServiceAccountSecret permission, which is separate from the permission to update.")]
    public static async Task<ServiceAccountCreatedSummary> RotateServiceAccountSecretAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the service account whose secret to rotate.")] Guid serviceAccountGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var rotated = await client.V1.ServiceAccounts[serviceAccountGuid].RotateSecret
            .PostAsync(cancellationToken: cancellationToken);

        return rotated?.ToCreatedSummary()
            ?? throw new InvalidOperationException("The server returned no content for the rotated secret.");
    }

    [McpServerTool(Name = "fargo_serviceaccounts_delete")]
    [Description("Delete a service account by its GUID. Anything authenticating with it stops working. This cannot be undone.")]
    public static async Task<string> DeleteServiceAccountAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the service account to delete.")] Guid serviceAccountGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.ServiceAccounts[serviceAccountGuid].DeleteAsync(cancellationToken: cancellationToken);

        return $"Service account '{serviceAccountGuid}' deleted.";
    }

    [McpServerTool(Name = "fargo_service_account_events_list")]
    [Description("List service account events: the history of what happened to service accounts (created, edited, activated, deactivated, permissions changed, partitions changed, secret rotated), optionally filtered by service account, event type, actor, and time period. An edit lists the names of the changed fields, never their values. Each event carries the GUID of the actor that caused it (the system actor when no user or service account did). The events belong to their service account and are deleted with it, so there is no deletion event. Requires the ReadServiceAccountEvents permission; only events of service accounts accessible to the caller are returned.")]
    public static async Task<ListResult<ServiceAccountEventSummary>> ListServiceAccountEventsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Only return events of this service account GUID.")] Guid? serviceAccountGuid = null,
        [Description("Only return events of this type id (see fargo_metadata_get, catalog 'service-account-event-types').")] int? eventType = null,
        [Description("Only return events caused by this actor GUID. Events keep the actor GUID after the actor is deleted.")] Guid? actorGuid = null,
        [Description("Only return events that occurred at or after this instant (ISO 8601 UTC).")] DateTimeOffset? periodStart = null,
        [Description("Only return events that occurred at or before this instant (ISO 8601 UTC).")] DateTimeOffset? periodEnd = null,
        [Description("Page number to retrieve, starting at 1.")] int? page = null,
        [Description("Maximum number of events to return per page.")] int? limit = null,
        [Description("Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, serviceaccounteventtype, serviceaccountguid. Default: occurredat.")] string? sort = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.ServiceAccountEvents.GetAsync(request =>
        {
            if (serviceAccountGuid.HasValue)
            {
                request.QueryParameters.ServiceAccountGuid = serviceAccountGuid.Value;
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

        return ListResult<ServiceAccountEventSummary>.From(
            result?.Items?.Select(e => e.ToSummary()).ToArray(),
            result?.TotalCount,
            result?.Page,
            result?.TotalPages,
            result?.HasNextPage,
            result?.Sort);
    }
}

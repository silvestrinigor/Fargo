using Fargo.Client.ErrorHandling;
using Fargo.Client.Models;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Fargo.Web.Partitions;
using System.Globalization;

namespace Fargo.Web.Users;

/// <summary>
/// Reads and changes users and user groups for the signed-in user and hides the generated client types from the
/// components.
/// </summary>
/// <remarks>
/// API errors propagate as <see cref="FargoApiException"/>. After a change it forgets the cached name, and after a
/// change that can alter what someone may do (groups, permissions, partitions, activation, parent) it drops the cached
/// access of the session, since the signed-in user may be the one changed.
/// </remarks>
public sealed class UserService(
    CurrentUserApi api,
    NameResolver nameResolver,
    UserAccessService access,
    PartitionService partitionService)
{
    /// <summary>One page of a user's history, newest first.</summary>
    public async Task<HistoryPage> GetUserHistoryAsync(
        Guid userGuid, int page, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var result = await client.V1.UserEvents.GetAsync(request =>
        {
            request.QueryParameters.UserGuid = userGuid;
            request.QueryParameters.Sort = "-occurredat";
            request.QueryParameters.Page = page;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        var entries = (result?.Items ?? [])
            .Where(e => e.Guid.HasValue)
            .Select(e => new HistoryEntry(e.Guid!.Value, e.EventType ?? 0, e.OccurredAt, e.ActorGuid))
            .ToList();

        return new HistoryPage(entries, result?.TotalCount ?? entries.Count, result?.HasNextPage ?? false);
    }

    /// <summary>One page of a user group's history, newest first.</summary>
    public async Task<HistoryPage> GetUserGroupHistoryAsync(
        Guid userGroupGuid, int page, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var result = await client.V1.UserGroupEvents.GetAsync(request =>
        {
            request.QueryParameters.UserGroupGuid = userGroupGuid;
            request.QueryParameters.Sort = "-occurredat";
            request.QueryParameters.Page = page;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        var entries = (result?.Items ?? [])
            .Where(e => e.Guid.HasValue)
            .Select(e => new HistoryEntry(e.Guid!.Value, e.EventType ?? 0, e.OccurredAt, e.ActorGuid))
            .ToList();

        return new HistoryPage(entries, result?.TotalCount ?? entries.Count, result?.HasNextPage ?? false);
    }

    /// <summary>The largest page the API returns.</summary>
    public const int PageSize = 1000;

    /// <summary>
    /// One page of users matching <paramref name="query"/>, in the order the API returns them.
    /// </summary>
    public async Task<UserPage> GetUsersPageAsync(
        UserQuery query, int page, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var response = await client.V1.Users.GetAsync(request =>
        {
            request.QueryParameters.Search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
            request.QueryParameters.UserGroupGuids = query.UserGroupGuids is { Count: > 0 } groups
                ? [.. groups.Select(g => (Guid?)g)]
                : null;
            request.QueryParameters.Ungrouped = query.Ungrouped ? true : null;
            request.QueryParameters.WithoutVisibleGroup = query.WithoutVisibleGroup ? true : null;
            request.QueryParameters.Page = page;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        var items = (response?.Items ?? [])
            .Where(u => u.Guid.HasValue)
            .Select(u => new UserListItem(
                u.Guid!.Value,
                u.Nameid ?? string.Empty,
                Blank(u.FirstName),
                Blank(u.LastName),
                u.IsActive ?? true,
                u.IsAdmin ?? false,
                Guids(u.UserGroups)))
            .ToList();

        return new UserPage(items, response?.TotalCount ?? items.Count, response?.HasNextPage ?? false);
    }

    /// <summary>
    /// One page of user groups matching <paramref name="query"/>, in the order the API returns them.
    /// </summary>
    public async Task<UserGroupPage> GetGroupsPageAsync(
        UserGroupQuery query, int page, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var response = await client.V1.UserGroups.GetAsync(request =>
        {
            request.QueryParameters.Search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
            request.QueryParameters.ParentUserGroupGuid = query.ParentUserGroupGuid;
            request.QueryParameters.RootsOnly = query.RootsOnly ? true : null;
            request.QueryParameters.WithoutVisibleParentGroup = query.WithoutVisibleParentGroup ? true : null;
            request.QueryParameters.Page = page;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        var items = (response?.Items ?? [])
            .Where(g => g.Guid.HasValue)
            .Select(g => new UserGroupListItem(
                g.Guid!.Value,
                g.Nameid ?? string.Empty,
                Blank(g.Description),
                g.IsActive ?? true,
                g.IsAdminUserGroup ?? false,
                g.ParentUserGroup))
            .ToList();

        return new UserGroupPage(items, response?.TotalCount ?? items.Count, response?.HasNextPage ?? false);
    }

    /// <summary>
    /// Every user the signed-in user can see, read page by page.
    /// </summary>
    public async Task<IReadOnlyList<UserListItem>> GetAllUsersAsync(CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        var result = new List<UserListItem>();

        for (var page = 1; ; page++)
        {
            var current = page;

            var response = await client.V1.Users.GetAsync(request =>
            {
                request.QueryParameters.Page = current;
                request.QueryParameters.Limit = PageSize;
            }, cancellationToken);

            result.AddRange((response?.Items ?? [])
                .Where(u => u.Guid.HasValue)
                .Select(u => new UserListItem(
                    u.Guid!.Value,
                    u.Nameid ?? string.Empty,
                    Blank(u.FirstName),
                    Blank(u.LastName),
                    u.IsActive ?? true,
                    u.IsAdmin ?? false,
                    Guids(u.UserGroups))));

            if (response?.HasNextPage != true)
            {
                return result;
            }
        }
    }

    /// <summary>
    /// Every user group the signed-in user can see, read page by page.
    /// </summary>
    public async Task<IReadOnlyList<UserGroupListItem>> GetAllGroupsAsync(CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        var result = new List<UserGroupListItem>();

        for (var page = 1; ; page++)
        {
            var current = page;

            var response = await client.V1.UserGroups.GetAsync(request =>
            {
                request.QueryParameters.Page = current;
                request.QueryParameters.Limit = PageSize;
            }, cancellationToken);

            result.AddRange((response?.Items ?? [])
                .Where(g => g.Guid.HasValue)
                .Select(g => new UserGroupListItem(
                    g.Guid!.Value,
                    g.Nameid ?? string.Empty,
                    Blank(g.Description),
                    g.IsActive ?? true,
                    g.IsAdminUserGroup ?? false,
                    g.ParentUserGroup)));

            if (response?.HasNextPage != true)
            {
                return result;
            }
        }
    }

    /// <returns><see langword="null"/> when the user does not exist or the signed-in user cannot see it.</returns>
    /// <remarks>Groups and partitions carry no name yet; fill them in with <see cref="ResolveNamesAsync(UserDetails, CancellationToken)"/>.</remarks>
    public async Task<UserDetails?> GetUserAsync(Guid userGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        UserDto? dto;

        try
        {
            dto = await client.V1.Users[userGuid].GetAsync(cancellationToken: cancellationToken);
        }
        catch (NotFoundApiException)
        {
            return null;
        }

        if (dto is null)
        {
            return null;
        }

        UserResolvedAuthorizationDto? resolved = null;
        try
        {
            resolved = await client.V1.Users[userGuid].ResolvedAuthorization.GetAsync(cancellationToken: cancellationToken);
        }
        catch (NotFoundApiException)
        {
            // Older servers do not expose the resolved view; direct lists still keep the page usable.
        }

        var authorization = resolved is null
            ? null
            : new UserAuthorizationView(
                [.. (resolved.Permissions ?? []).Where(x => x.Permission.HasValue).Select(x => new PermissionAuthorizationView(
                    x.Permission!.Value,
                    (AuthorizationStateView)(x.DirectState ?? 0),
                    (AuthorizationStateView)(x.EffectiveState ?? 0),
                    x.IsImplicit ?? false,
                    [.. (x.Sources ?? [])
                        .Where(source => source.UserGroupGuid.HasValue)
                        .Select(source => source.UserGroupGuid!.Value)
                        .Distinct()
                        .Select(guid => new NamedReference(guid, null))]))],
                [.. (resolved.PartitionAccesses ?? []).Where(x => x.PartitionGuid.HasValue).Select(x => new PartitionAuthorizationView(
                    new NamedReference(x.PartitionGuid!.Value, null),
                    (AuthorizationStateView)(x.DirectState ?? 0),
                    x.DirectAccessType,
                    (AuthorizationStateView)(x.EffectiveState ?? 0),
                    x.EffectiveAccessType,
                    x.IsImplicit ?? false,
                    x.IsInherited ?? false))]);

        var directPermissions = authorization?.Permissions
            .Where(x => x.DirectState == AuthorizationStateView.Granted)
            .Select(x => (int?)x.Permission)
            .ToList() ?? dto.Permissions;
        var directAccesses = authorization?.Partitions
            .Where(x => x.DirectState == AuthorizationStateView.Granted)
            .Select(x => (Guid?)x.Partition.Guid)
            .ToList() ?? dto.PartitionAccesses;

        return new UserDetails(
            userGuid,
            dto.Nameid ?? string.Empty,
            Blank(dto.FirstName),
            Blank(dto.LastName),
            Blank(dto.Description),
            dto.IsActive ?? true,
            dto.IsAdmin ?? false,
            Blank(dto.Authentication?.DefaultPasswordExpirationPeriod),
            dto.Authentication?.RequirePasswordChangeAt,
            References(dto.UserGroups),
            Access(directPermissions, dto.Partitions, directAccesses),
            authorization);
    }

    /// <returns><see langword="null"/> when the group does not exist or the signed-in user cannot see it.</returns>
    public async Task<UserGroupDetails?> GetGroupAsync(Guid groupGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        UserGroupDto? dto;

        try
        {
            dto = await client.V1.UserGroups[groupGuid].GetAsync(cancellationToken: cancellationToken);
        }
        catch (NotFoundApiException)
        {
            return null;
        }

        if (dto is null)
        {
            return null;
        }

        var inheritedPermissionRules = new List<(Guid Guid, string Name, IReadOnlyList<PermissionRuleDto> Rules)>();
        var parentGuid = dto.ParentUserGroup;
        var visitedParents = new HashSet<Guid>();
        while (parentGuid is { } parent && visitedParents.Add(parent))
        {
            UserGroupDto? parentDto;
            try
            {
                parentDto = await client.V1.UserGroups[parent].GetAsync(cancellationToken: cancellationToken);
            }
            catch (NotFoundApiException)
            {
                break;
            }

            if (parentDto is null || parentDto.IsActive is false)
            {
                break;
            }

            inheritedPermissionRules.Add((
                parent,
                parentDto.Nameid ?? string.Empty,
                parentDto.PermissionRules ?? []));
            parentGuid = parentDto.ParentUserGroup;
        }

        var directRules = (dto.PermissionRules ?? [])
            .Where(x => x.Permission.HasValue)
            .ToDictionary(x => x.Permission!.Value);
        var permissionIds = directRules.Keys
            .Union(inheritedPermissionRules.SelectMany(x => x.Rules)
                .Where(x => x.Permission.HasValue)
                .Select(x => x.Permission!.Value))
            .Distinct();

        var accessRules = (dto.PartitionAccessRules ?? [])
            .Where(x => x.PartitionGuid.HasValue)
            .ToDictionary(x => x.PartitionGuid!.Value);
        IReadOnlyList<PartitionItem> visiblePartitions = [];
        try
        {
            visiblePartitions = await partitionService.GetAllAsync(cancellationToken);
        }
        catch (FargoApiException)
        {
            // Without ReadPartition, configured references remain visible as restricted after name resolution.
        }

        var partitionGuids = visiblePartitions.Count > 0
            ? visiblePartitions.Select(x => x.Guid).Union(accessRules.Keys).Distinct()
            : accessRules.Keys;

        var authorization = new UserAuthorizationView(
            [.. permissionIds.Select(permission =>
            {
                directRules.TryGetValue(permission, out var direct);
                var inherited = inheritedPermissionRules
                    .Where(group => group.Rules.Any(rule => rule.Permission == permission))
                    .ToList();
                var inheritedDeny = inherited.Any(group => group.Rules.Any(rule => rule.Permission == permission && rule.Deny is true));
                var inheritedGrant = inherited.Any(group => group.Rules.Any(rule => rule.Permission == permission && rule.Deny is not true));
                var directState = direct is null
                    ? AuthorizationStateView.Undefined
                    : direct.Deny is true ? AuthorizationStateView.Denied : AuthorizationStateView.Granted;
                var effectiveState = dto.IsActive is false
                    ? AuthorizationStateView.Undefined
                    : direct?.Deny is true || inheritedDeny
                        ? AuthorizationStateView.Denied
                        : direct is not null || inheritedGrant
                            ? AuthorizationStateView.Granted
                            : AuthorizationStateView.Undefined;
                return new PermissionAuthorizationView(
                    permission,
                    directState,
                    effectiveState,
                    direct is null && inherited.Count > 0,
                    [.. inherited.Select(group => new NamedReference(group.Guid, group.Name))]);
            })],
            [.. partitionGuids.Select(guid =>
            {
                accessRules.TryGetValue(guid, out var rule);
                var state = rule is null
                    ? AuthorizationStateView.Undefined
                    : AuthorizationStateView.Granted;
                var item = visiblePartitions.FirstOrDefault(x => x.Guid == guid);
                return new PartitionAuthorizationView(
                    new NamedReference(guid, item?.Name),
                    state,
                    rule?.AccessType,
                    state,
                    rule?.AccessType,
                    false,
                    false);
            })]);

        var directPermissions = (dto.PermissionRules ?? [])
            .Where(x => x.Permission.HasValue && x.Deny is not true)
            .Select(x => x.Permission)
            .ToList();
        var directAccesses = (dto.PartitionAccessRules ?? [])
            .Where(x => x.PartitionGuid.HasValue)
            .Select(x => x.PartitionGuid)
            .ToList();

        return new UserGroupDetails(
            groupGuid,
            dto.Nameid ?? string.Empty,
            Blank(dto.Description),
            dto.IsActive ?? true,
            dto.IsAdminUserGroup ?? false,
            dto.ParentUserGroup,
            Access(directPermissions, dto.Partitions, directAccesses),
            authorization);
    }

    /// <summary>
    /// A copy of <paramref name="user"/> with the names of its groups and partitions.
    /// </summary>
    public async Task<UserDetails> ResolveNamesAsync(UserDetails user, CancellationToken cancellationToken = default)
    {
        var groupsTask = nameResolver.UserGroupsAsync(user.Groups.Select(g => g.Guid), cancellationToken);
        var accessTask = ResolveAsync(user.Access, cancellationToken);
        var authorizationTask = ResolveAuthorizationNamesAsync(user.ResolvedAuthorization, cancellationToken);

        return user with
        {
            Groups = Named(user.Groups, await groupsTask),
            Access = await accessTask,
            ResolvedAuthorization = await authorizationTask,
        };
    }

    public async Task<UserGroupDetails> ResolveNamesAsync(UserGroupDetails group, CancellationToken cancellationToken = default)
        => group with
        {
            Access = await ResolveAsync(group.Access, cancellationToken),
            ResolvedAuthorization = await ResolveAuthorizationNamesAsync(group.ResolvedAuthorization, cancellationToken),
        };

    public async Task<Guid> CreateUserAsync(UserCreateModel model, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var guid = await client.V1.Users.PostAsync(
            new UserCreateDto
            {
                Nameid = model.Nameid.Trim(),
                FirstName = Blank(model.FirstName?.Trim()),
                LastName = Blank(model.LastName?.Trim()),
                Description = Blank(model.Description?.Trim()),
                Authentication = new UserAuthenticationCreateDto
                {
                    Password = model.Password,
                    DefaultPasswordExpirationPeriod = model.PasswordExpirationDays is { } days ? DurationText(days) : null
                },
                UserGroupsToAdd = model.Groups.Select(g => (Guid?)g.Guid).ToList(),
                PartitionsToAdd = model.Partitions.Select(p => (Guid?)p.Guid).ToList()
            },
            cancellationToken: cancellationToken);

        return guid ?? throw new InvalidOperationException("The API created the user without returning its identifier.");
    }

    public async Task<Guid> CreateGroupAsync(UserGroupCreateModel model, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var guid = await client.V1.UserGroups.PostAsync(
            new UserGroupCreateDto
            {
                Nameid = model.Nameid.Trim(),
                Description = Blank(model.Description?.Trim()),
                ParentUserGroup = model.ParentGuid,
                PartitionsToAdd = model.Partitions.Select(p => (Guid?)p.Guid).ToList()
            },
            cancellationToken: cancellationToken);

        return guid ?? throw new InvalidOperationException("The API created the user group without returning its identifier.");
    }

    /// <summary>
    /// Sends the changes of one topic. Each topic is one request, so the save either succeeds or changes nothing.
    /// </summary>
    public async Task SaveUserAsync(Guid userGuid, UserChanges changes, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        var user = client.V1.Users[userGuid];

        try
        {
            if (changes.Fields is { } fields)
            {
                await user.PatchAsync(fields, cancellationToken: cancellationToken);
            }

            if (changes.Groups is { } groups)
            {
                await user.UserGroups.PutAsync(groups, cancellationToken: cancellationToken);
            }

            if (changes.Permissions is { } permissions)
            {
                await user.Permissions.PutAsync(permissions, cancellationToken: cancellationToken);
            }

            if (changes.Partitions is { } partitions)
            {
                await user.Partitions.PutAsync(partitions, cancellationToken: cancellationToken);
            }
        }
        finally
        {
            nameResolver.ForgetUser(userGuid);

            if (changes.Fields is null)
            {
                await access.InvalidateAsync();
            }
        }
    }

    public async Task SaveGroupAsync(Guid groupGuid, UserGroupChanges changes, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        var group = client.V1.UserGroups[groupGuid];

        try
        {
            if (changes.Fields is { } fields)
            {
                await group.PatchAsync(fields, cancellationToken: cancellationToken);
            }

            if (changes.NewParentGuid is { } parent)
            {
                await group.Parent.PutAsync(new ParentUserGroupDto { ParentUserGroupGuid = parent }, cancellationToken: cancellationToken);
            }
            else if (changes.RemoveParent)
            {
                await group.Parent.DeleteAsync(cancellationToken: cancellationToken);
            }

            if (changes.Permissions is { } permissions)
            {
                await group.Permissions.PutAsync(permissions, cancellationToken: cancellationToken);
            }

            if (changes.Partitions is { } partitions)
            {
                await group.Partitions.PutAsync(partitions, cancellationToken: cancellationToken);
            }
        }
        finally
        {
            nameResolver.ForgetUserGroup(groupGuid);

            if (changes.Fields is null)
            {
                await access.InvalidateAsync();
            }
        }
    }

    /// <summary>
    /// Moves a user group under a new parent (its own endpoint and permission), or to the top when the parent is
    /// <see langword="null"/>.
    /// </summary>
    public Task MoveGroupAsync(Guid groupGuid, Guid? newParentGuid, CancellationToken cancellationToken = default)
        => SaveGroupAsync(
            groupGuid,
            newParentGuid is { } parent ? new UserGroupChanges(NewParentGuid: parent) : new UserGroupChanges(RemoveParent: true),
            cancellationToken);

    /// <summary>
    /// Moves a user into a group: adds the target membership and, when the user was dragged from a group rather than
    /// the ungrouped root, removes that one. Without a target group the user only leaves the one it was dragged from.
    /// The user's other memberships stay.
    /// </summary>
    public Task MoveUserToGroupAsync(
        Guid userGuid, Guid? fromGroupGuid, Guid? toGroupGuid, CancellationToken cancellationToken = default)
        => SaveUserAsync(userGuid, new UserChanges(Groups: new UserGroupsChangeDto
        {
            UserGroupsToAdd = toGroupGuid is { } to ? [to] : [],
            UserGroupsToRemove = fromGroupGuid is { } from ? [from] : []
        }), cancellationToken);

    public async Task SetUserActiveAsync(Guid userGuid, bool isActive, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Users[userGuid].IsActive.PutAsync(new ActiveStateDto { IsActive = isActive }, cancellationToken: cancellationToken);

        await access.InvalidateAsync();
    }

    public async Task SetGroupActiveAsync(Guid groupGuid, bool isActive, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.UserGroups[groupGuid].IsActive.PutAsync(new ActiveStateDto { IsActive = isActive }, cancellationToken: cancellationToken);

        await access.InvalidateAsync();
    }

    public async Task DeleteUserAsync(Guid userGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Users[userGuid].DeleteAsync(cancellationToken: cancellationToken);

        nameResolver.ForgetUser(userGuid);
    }

    public async Task DeleteGroupAsync(Guid groupGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.UserGroups[groupGuid].DeleteAsync(cancellationToken: cancellationToken);

        nameResolver.ForgetUserGroup(groupGuid);

        await access.InvalidateAsync();
    }

    /// <summary>
    /// Sets a new password for another user. The password is sent once and not kept.
    /// </summary>
    public async Task ResetPasswordAsync(Guid userGuid, string password, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Users[userGuid].Password.PutAsync(new PasswordResetDto { Password = password }, cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Sets how many days a password lasts, or removes the expiration when <paramref name="days"/> is <see langword="null"/>.
    /// </summary>
    public async Task SetPasswordExpirationAsync(Guid userGuid, int? days, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        var expiration = client.V1.Users[userGuid].PasswordExpiration;

        if (days is { } value)
        {
            await expiration.PutAsync(new PasswordExpirationDto { ExpirationPeriod = DurationText(value) }, cancellationToken: cancellationToken);
        }
        else
        {
            await expiration.DeleteAsync(cancellationToken: cancellationToken);
        }
    }

    /// <summary>
    /// Reads the API's <c>TimeSpan</c> text (<c>d.hh:mm:ss</c>) as whole days.
    /// </summary>
    public static int? Days(string? duration)
        => TimeSpan.TryParse(duration, CultureInfo.InvariantCulture, out var span) ? (int)Math.Round(span.TotalDays) : null;

    private static string DurationText(int days) => TimeSpan.FromDays(days).ToString("c", CultureInfo.InvariantCulture);

    private async Task<ActorAccessModel> ResolveAsync(ActorAccessModel model, CancellationToken cancellationToken)
    {
        var names = await nameResolver.PartitionsAsync(
            model.Partitions.Concat(model.PartitionAccesses).Select(p => p.Guid), cancellationToken);

        return new ActorAccessModel
        {
            Permissions = [.. model.Permissions],
            Partitions = Named(model.Partitions, names),
            PartitionAccesses = Named(model.PartitionAccesses, names)
        };
    }

    private async Task<UserAuthorizationView?> ResolveAuthorizationNamesAsync(
        UserAuthorizationView? authorization,
        CancellationToken cancellationToken)
    {
        if (authorization is null)
        {
            return null;
        }

        var missing = authorization.Partitions
            .Where(x => x.Partition.Name is null)
            .Select(x => x.Partition.Guid)
            .ToList();
        var partitionNamesTask = nameResolver.PartitionsAsync(missing, cancellationToken);
        var sourceReferences = authorization.Permissions
            .SelectMany(x => x.Sources ?? [])
            .GroupBy(x => x.Guid)
            .Select(x => x.First())
            .ToList();
        var groupNamesTask = nameResolver.UserGroupsAsync(sourceReferences.Select(x => x.Guid), cancellationToken);

        var names = await partitionNamesTask;
        var partitions = authorization.Partitions
            .Select(x => x.Partition.Name is not null
                ? x
                : x with { Partition = Named([x.Partition], names).Single() })
            .ToList();
        var groupNames = await groupNamesTask;
        var permissions = authorization.Permissions
            .Select(x => x with
            {
                Sources = x.Sources is null ? null : Named(x.Sources, groupNames),
            })
            .ToList();

        return authorization with { Permissions = permissions, Partitions = partitions };
    }

    internal static ActorAccessModel Access(IEnumerable<int?>? permissions, IEnumerable<Guid?>? partitions, IEnumerable<Guid?>? accesses)
        => new()
        {
            Permissions = (permissions ?? []).Where(p => p.HasValue).Select(p => p!.Value).ToHashSet(),
            Partitions = References(partitions),
            PartitionAccesses = References(accesses)
        };

    internal static List<NamedReference> Named(IEnumerable<NamedReference> references, IReadOnlyDictionary<Guid, ResolvedName> names)
        => references
            .Select(r => names.GetValueOrDefault(r.Guid) is { } name
                ? r with { Name = name.Name, State = name.State }
                : r with { State = ReferenceState.Unavailable })
            .ToList();

    private static List<NamedReference> References(IEnumerable<Guid?>? guids)
        => Guids(guids).Select(g => new NamedReference(g, null)).ToList();

    private static List<Guid> Guids(IEnumerable<Guid?>? guids)
        => (guids ?? []).Where(g => g.HasValue).Select(g => g!.Value).Distinct().ToList();

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;
}

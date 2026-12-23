using Fargo.Web.Common;

namespace Fargo.Web.Users;

/// <summary>
/// One user as the tree shows it.
/// </summary>
/// <param name="Groups">The groups the user is a member of, including ones the signed-in user cannot see.</param>
public sealed record UserListItem(
    Guid Guid,
    string Nameid,
    string? FirstName,
    string? LastName,
    bool IsActive,
    bool IsAdmin,
    IReadOnlyList<Guid> Groups)
{
    /// <summary>The first and last name, or <see langword="null"/> when neither is set.</summary>
    public string? FullName => UserNames.Full(FirstName, LastName);
}

/// <summary>
/// One user group as the tree shows it.
/// </summary>
/// <param name="ParentGuid">The parent group, which may be one the signed-in user cannot see.</param>
public sealed record UserGroupListItem(
    Guid Guid,
    string Nameid,
    string? Description,
    bool IsActive,
    bool IsAdmin,
    Guid? ParentGuid);

/// <summary>One page of users.</summary>
public sealed record UserPage(IReadOnlyList<UserListItem> Items, int TotalCount, bool HasNextPage);

/// <summary>One page of user groups.</summary>
public sealed record UserGroupPage(IReadOnlyList<UserGroupListItem> Items, int TotalCount, bool HasNextPage);

/// <summary>
/// What a list of users asks for. The filters are exclusive: a search ignores the bucket flags.
/// </summary>
/// <param name="UserGroupGuids">The members of these groups; <see langword="null"/> or empty for no group filter.</param>
/// <param name="Ungrouped">Only users in no group at all.</param>
/// <param name="WithoutVisibleGroup">Only users whose every group is one the caller cannot see.</param>
public sealed record UserQuery(
    string? Search = null,
    IReadOnlyList<Guid>? UserGroupGuids = null,
    bool Ungrouped = false,
    bool WithoutVisibleGroup = false);

/// <summary>
/// What a list of user groups asks for. The filters are exclusive: a search ignores the bucket flags.
/// </summary>
/// <param name="ParentUserGroupGuid">The direct children of this group.</param>
/// <param name="RootsOnly">Only groups that have no parent.</param>
/// <param name="WithoutVisibleParentGroup">Only groups whose parent is one the caller cannot see.</param>
public sealed record UserGroupQuery(
    string? Search = null,
    Guid? ParentUserGroupGuid = null,
    bool RootsOnly = false,
    bool WithoutVisibleParentGroup = false);

/// <summary>
/// A request to move a user group under a new parent, raised when it is dropped onto another group in the tree. Without a
/// parent the group was dropped on the top level and loses its parent.
/// </summary>
public sealed record UserGroupMoveRequest(Guid GroupGuid, string GroupName, Guid? NewParentGuid, string? NewParentName);

/// <summary>
/// A request to move a user into a group, raised when the user is dropped onto a group in the tree. When
/// <paramref name="FromGroupGuid"/> is set, the membership it was dragged from is removed; otherwise the user was
/// ungrouped and is only added. Without <paramref name="ToGroupGuid"/> the user was dropped on the top level and only
/// leaves the group it was dragged from.
/// </summary>
public sealed record UserMoveRequest(
    Guid UserGuid, string UserName, Guid? FromGroupGuid, string? FromGroupName, Guid? ToGroupGuid, string? ToGroupName);

/// <param name="PasswordExpiration">How long a new password lasts, in the API's <c>TimeSpan</c> text, or none.</param>
/// <param name="RequirePasswordChangeAt">When the current password expires, or <see langword="null"/> when it does not.</param>
public sealed record UserDetails(
    Guid Guid,
    string Nameid,
    string? FirstName,
    string? LastName,
    string? Description,
    bool IsActive,
    bool IsAdmin,
    string? PasswordExpiration,
    DateTimeOffset? RequirePasswordChangeAt,
    IReadOnlyList<NamedReference> Groups,
    ActorAccessModel Access,
    UserAuthorizationView? ResolvedAuthorization = null)
{
    public string? FullName => UserNames.Full(FirstName, LastName);
}

public sealed record UserGroupDetails(
    Guid Guid,
    string Nameid,
    string? Description,
    bool IsActive,
    bool IsAdmin,
    Guid? ParentGuid,
    ActorAccessModel Access,
    UserAuthorizationView? ResolvedAuthorization = null);

/// <summary>
/// The topics of the user details and of its edit form.
/// </summary>
public static class UserTabs
{
    public const string General = "general";

    public const string Groups = "groups";

    public const string Permissions = "permissions";

    public const string Partitions = "partitions";

    public const string Password = "password";

    public const string History = "history";

    /// <summary>The topics the edit form has; Password is changed by its own actions.</summary>
    public static readonly IReadOnlyList<string> Editable = [General, Groups, Permissions, Partitions];
}

/// <summary>
/// The topics of the user group details and of its edit form.
/// </summary>
public static class UserGroupTabs
{
    public const string General = "general";

    public const string Hierarchy = "hierarchy";

    public const string Members = "members";

    public const string Permissions = "permissions";

    public const string Partitions = "partitions";

    public const string History = "history";

    /// <summary>The topics the edit form has; Members is edited on each user.</summary>
    public static readonly IReadOnlyList<string> Editable = [General, Hierarchy, Permissions, Partitions];
}

internal static class UserNames
{
    public static string? Full(string? first, string? last)
    {
        var parts = new[] { first, last }.Where(n => !string.IsNullOrWhiteSpace(n)).ToList();

        return parts.Count == 0 ? null : string.Join(" ", parts);
    }
}

using System.Globalization;
using Fargo.Web.Common;

namespace Fargo.Web.Users;

/// <summary>
/// The user groups the signed-in user can see, nested by parent group, with each group's users inside it.
/// </summary>
/// <remarks>
/// A user who belongs to several groups is under each of them. A user in no visible group is in
/// <see cref="Ungrouped"/>, which the tree shows as a last root. Users and groups are sorted by nameid.
/// </remarks>
public sealed class UserTree
{
    private readonly Dictionary<Guid, UserListItem> users;
    private readonly Dictionary<Guid, List<UserListItem>> members = [];
    private readonly List<UserListItem> ungrouped = [];
    private readonly List<RestrictedUserGroup> restrictedGroups = [];

    public UserTree(IEnumerable<UserGroupListItem> groups, IEnumerable<UserListItem> users)
    {
        Groups = new Hierarchy<UserGroupListItem>(groups, g => g.Guid, g => g.ParentGuid, g => g.Nameid);
        this.users = users.ToDictionary(u => u.Guid);

        var comparer = StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: true);
        var restricted = new Dictionary<Guid, List<UserListItem>>();

        foreach (var user in this.users.Values.OrderBy(u => u.Nameid, comparer))
        {
            var memberships = user.Groups.Distinct().ToList();

            if (memberships.Count == 0)
            {
                ungrouped.Add(user);

                continue;
            }

            foreach (var group in memberships.Where(Groups.Contains))
            {
                (members.TryGetValue(group, out var list) ? list : members[group] = []).Add(user);
            }

            // A membership whose group the actor cannot load: the user still belongs to it, so it is shown under a
            // placeholder for that group, not treated as ungrouped.
            foreach (var group in memberships.Where(g => !Groups.Contains(g)))
            {
                (restricted.TryGetValue(group, out var list) ? list : restricted[group] = []).Add(user);
            }
        }

        AllUsers = this.users.Values.OrderBy(u => u.Nameid, comparer).ToList();

        // One placeholder per hidden group, ordered by short id so the labels sort stably.
        restrictedGroups = restricted
            .Select(e => new RestrictedUserGroup(e.Key, e.Value))
            .OrderBy(g => g.ShortId, StringComparer.Ordinal)
            .ToList();
    }

    public static UserTree Empty { get; } = new([], []);

    public Hierarchy<UserGroupListItem> Groups { get; }

    public int UserCount => users.Count;

    public int GroupCount => Groups.Count;

    public bool IsEmpty => users.Count == 0 && Groups.Count == 0;

    /// <summary>Users that belong to no group at all. They sit at the root next to the groups.</summary>
    public IReadOnlyList<UserListItem> Ungrouped => ungrouped;

    /// <summary>Every user sorted by nameid, for the flat view when the actor cannot read groups.</summary>
    public IReadOnlyList<UserListItem> AllUsers { get; }

    /// <summary>One entry per group the actor cannot see that at least one visible user belongs to.</summary>
    public IReadOnlyList<RestrictedUserGroup> RestrictedGroups => restrictedGroups;

    public UserListItem? FindUser(Guid guid) => users.GetValueOrDefault(guid);

    public IReadOnlyList<UserListItem> MembersOf(Guid groupGuid)
        => members.TryGetValue(groupGuid, out var list) ? list : [];

    /// <summary>Whether a user belongs to at least one group the actor cannot see.</summary>
    public bool HasHiddenMembership(UserListItem user) => user.Groups.Any(g => !Groups.Contains(g));

    /// <summary>
    /// What a search shows: the groups and users whose nameid, name or description contains it, the members of
    /// matching groups, and the groups that lead to them, which the tree shows open. Everything without a search.
    /// </summary>
    public UserTreeFilter Filter(string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return new UserTreeFilter(false, 0,
                Groups.All.Select(g => g.Guid).ToHashSet(), users.Keys.ToHashSet(), new HashSet<Guid>());
        }

        var matchedGroups = Groups.All
            .Where(g => TextSearch.Contains(g.Nameid, search) || TextSearch.Contains(g.Description, search))
            .Select(g => g.Guid)
            .ToHashSet();

        var matchedUsers = users.Values
            .Where(u => TextSearch.Contains(u.Nameid, search) || TextSearch.Contains(u.FullName, search))
            .Select(u => u.Guid)
            .ToHashSet();

        var visibleUsers = new HashSet<Guid>(matchedUsers);

        foreach (var group in matchedGroups)
        {
            visibleUsers.UnionWith(MembersOf(group).Select(u => u.Guid));
        }

        var visibleGroups = new HashSet<Guid>(matchedGroups);
        var open = new HashSet<Guid>();

        void ShowPathTo(Guid group, bool openIt)
        {
            visibleGroups.Add(group);

            if (openIt)
            {
                open.Add(group);
            }

            foreach (var ancestor in Groups.AncestorsOf(group))
            {
                visibleGroups.Add(ancestor.Guid);
                open.Add(ancestor.Guid);
            }
        }

        foreach (var group in matchedGroups)
        {
            ShowPathTo(group, openIt: false);
        }

        foreach (var user in matchedUsers.Select(g => users[g]))
        {
            foreach (var group in user.Groups.Where(Groups.Contains))
            {
                ShowPathTo(group, openIt: true);
            }
        }

        return new UserTreeFilter(true, matchedGroups.Count + matchedUsers.Count, visibleGroups, visibleUsers, open);
    }
}

/// <param name="Matches">How many groups and users match the search.</param>
/// <param name="Open">The groups shown open so the matches inside them are in sight.</param>
public sealed record UserTreeFilter(
    bool IsSearch,
    int Matches,
    IReadOnlySet<Guid> VisibleGroups,
    IReadOnlySet<Guid> VisibleUsers,
    IReadOnlySet<Guid> Open);

/// <summary>
/// A group the actor cannot see, standing for the users it holds. Named by its short id, since its real name cannot
/// be read.
/// </summary>
public sealed record RestrictedUserGroup(Guid Guid, IReadOnlyList<UserListItem> Users)
{
    public string ShortId => Common.Identifiers.Short(Guid);
}

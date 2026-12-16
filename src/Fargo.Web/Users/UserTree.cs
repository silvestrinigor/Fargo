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

    public UserTree(IEnumerable<UserGroupListItem> groups, IEnumerable<UserListItem> users)
    {
        Groups = new Hierarchy<UserGroupListItem>(groups, g => g.Guid, g => g.ParentGuid, g => g.Nameid);
        this.users = users.ToDictionary(u => u.Guid);

        var comparer = StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: true);

        foreach (var user in this.users.Values.OrderBy(u => u.Nameid, comparer))
        {
            var visible = user.Groups.Where(Groups.Contains).Distinct().ToList();

            if (visible.Count == 0)
            {
                ungrouped.Add(user);
            }

            foreach (var group in visible)
            {
                (members.TryGetValue(group, out var list) ? list : members[group] = []).Add(user);
            }
        }
    }

    public static UserTree Empty { get; } = new([], []);

    public Hierarchy<UserGroupListItem> Groups { get; }

    public int UserCount => users.Count;

    public int GroupCount => Groups.Count;

    public bool IsEmpty => users.Count == 0 && Groups.Count == 0;

    public IReadOnlyList<UserListItem> Ungrouped => ungrouped;

    public UserListItem? FindUser(Guid guid) => users.GetValueOrDefault(guid);

    public IReadOnlyList<UserListItem> MembersOf(Guid groupGuid)
        => members.TryGetValue(groupGuid, out var list) ? list : [];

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

using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.UserGroups;

/// <summary>
/// Renders user groups as a tree, nesting child groups under their parent and member users
/// under each group.
/// </summary>
/// <remarks>
/// Users that belong to no group appear at the root level, next to the top-level groups. A group
/// whose parent is not among the visible groups is also a root.
/// </remarks>
public sealed class TreeUserGroupsCommand : Command
{
    public TreeUserGroupsCommand(FargoApiClient client)
        : base("tree", """
            Show user groups as a tree: child groups nested under their parent,
            and member users nested under each group.

            Each line is tagged with its type ([group] or [user]). Users that
            are not in any group appear at the root level, alongside the
            top-level groups.

            Examples:
              fargo user-group tree
            """)
    {
        SetAction(async (_, cancellationToken) =>
        {
            var groups = (await client.V1.UserGroups.GetAsync(cancellationToken: cancellationToken))?.Items ?? [];
            var users = (await client.V1.Users.GetAsync(cancellationToken: cancellationToken))?.Items ?? [];

            var membershipsByUser = await ReadMembershipsAsync(client, users, cancellationToken);

            var usersByGroup = new Dictionary<Guid, List<UserSummaryDto>>();
            var ungrouped = new List<UserSummaryDto>();

            foreach (var user in users)
            {
                var memberships = user.Guid is { } userGuid && membershipsByUser.TryGetValue(userGuid, out var found)
                    ? found
                    : [];

                if (memberships.Count == 0)
                {
                    ungrouped.Add(user);
                    continue;
                }

                foreach (var groupGuid in memberships)
                {
                    if (!usersByGroup.TryGetValue(groupGuid, out var list))
                    {
                        usersByGroup[groupGuid] = list = [];
                    }

                    list.Add(user);
                }
            }

            var groupsByGuid = new Dictionary<Guid, UserGroupSummaryDto>();
            var childrenByParent = new Dictionary<Guid, List<UserGroupSummaryDto>>();
            var rootGroups = new List<UserGroupSummaryDto>();

            foreach (var group in groups)
            {
                if (group.Guid is { } guid)
                {
                    groupsByGuid[guid] = group;
                }
            }

            foreach (var group in groups)
            {
                var parentGuid = group.ParentUserGroup;

                // A group is a root when it has no parent, or its parent is not
                // among the groups we can see (orphaned parent -> treat as root).
                if (parentGuid is { } pg && groupsByGuid.ContainsKey(pg))
                {
                    if (!childrenByParent.TryGetValue(pg, out var siblings))
                    {
                        childrenByParent[pg] = siblings = [];
                    }

                    siblings.Add(group);
                }
                else
                {
                    rootGroups.Add(group);
                }
            }

            var roots = new List<TreeNode>();
            var visited = new HashSet<Guid>();

            foreach (var group in rootGroups.OrderBy(g => g.Nameid, StringComparer.OrdinalIgnoreCase))
            {
                roots.Add(BuildGroupNode(group, childrenByParent, usersByGroup, visited));
            }

            foreach (var user in ungrouped.OrderBy(u => u.Nameid, StringComparer.OrdinalIgnoreCase))
            {
                roots.Add(new TreeNode(UserLabel(user)));
            }

            if (roots.Count == 0)
            {
                Console.WriteLine("No user groups or users found.");
                return 0;
            }

            TreeWriter.WriteForest(roots);
            return 0;
        });
    }

    private static TreeNode BuildGroupNode(
        UserGroupSummaryDto group,
        IReadOnlyDictionary<Guid, List<UserGroupSummaryDto>> childrenByParent,
        IReadOnlyDictionary<Guid, List<UserSummaryDto>> usersByGroup,
        HashSet<Guid> visited)
    {
        var node = new TreeNode(GroupLabel(group));

        if (group.Guid is not { } guid || !visited.Add(guid))
        {
            // Missing GUID or already visited (cycle) -> do not recurse.
            return node;
        }

        if (childrenByParent.TryGetValue(guid, out var childGroups))
        {
            foreach (var child in childGroups.OrderBy(g => g.Nameid, StringComparer.OrdinalIgnoreCase))
            {
                node.Add(BuildGroupNode(child, childrenByParent, usersByGroup, visited));
            }
        }

        if (usersByGroup.TryGetValue(guid, out var members))
        {
            foreach (var user in members.OrderBy(u => u.Nameid, StringComparer.OrdinalIgnoreCase))
            {
                node.Add(UserLabel(user));
            }
        }

        return node;
    }

    private static string GroupLabel(UserGroupSummaryDto group)
    {
        var name = group.Nameid ?? group.Guid?.ToString() ?? "(unknown)";
        var label = $"[group] {name}";

        if (group.IsAdminUserGroup == true)
        {
            label += " [admin]";
        }

        if (group.IsActive == false)
        {
            label += " (inactive)";
        }

        return label;
    }

    /// <summary>
    /// The groups each user belongs to, read from the user's detail: the user list does not carry them.
    /// </summary>
    private static async Task<IReadOnlyDictionary<Guid, List<Guid>>> ReadMembershipsAsync(
        FargoApiClient client,
        IEnumerable<UserSummaryDto> users,
        CancellationToken cancellationToken)
    {
        var memberships = new System.Collections.Concurrent.ConcurrentDictionary<Guid, List<Guid>>();

        await Parallel.ForEachAsync(
            users.Where(u => u.Guid is not null),
            new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = cancellationToken },
            async (user, token) =>
            {
                var guid = user.Guid!.Value;
                var detail = await client.V1.Users[guid].GetAsync(cancellationToken: token);

                memberships[guid] = detail?.UserGroups?
                    .Where(g => g.HasValue)
                    .Select(g => g!.Value)
                    .ToList() ?? [];
            });

        return memberships;
    }

    private static string UserLabel(UserSummaryDto user)
    {
        var name = user.Nameid ?? user.Guid?.ToString() ?? "(unknown)";
        var label = $"[user]  {name}";

        if (user.IsAdmin == true)
        {
            label += " [admin]";
        }

        if (user.IsActive == false)
        {
            label += " (inactive)";
        }

        return label;
    }
}

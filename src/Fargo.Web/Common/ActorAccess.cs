using Fargo.Client.Models;

namespace Fargo.Web.Common;

/// <summary>
/// The access an actor carries (a user, a user group or a service account): its direct permissions, the partitions
/// it belongs to, and the partitions it grants access to.
/// </summary>
/// <remarks>
/// The edit forms change the lists in place; <see cref="Copy"/> keeps the starting values apart.
/// </remarks>
public sealed class ActorAccessModel
{
    public HashSet<int> Permissions { get; init; } = [];

    /// <summary>The partitions the actor itself is placed in, which decide who can see and change it.</summary>
    public List<NamedReference> Partitions { get; init; } = [];

    /// <summary>The partitions the actor can reach, at any depth below them.</summary>
    public List<NamedReference> PartitionAccesses { get; init; } = [];

    public ActorAccessModel Copy() => new()
    {
        Permissions = [.. Permissions],
        Partitions = [.. Partitions],
        PartitionAccesses = [.. PartitionAccesses]
    };
}

/// <summary>
/// Builds the requests for what changed in an <see cref="ActorAccessModel"/>.
/// </summary>
/// <remarks>
/// Each change has its own endpoint (<c>PUT .../permissions</c>, <c>PUT .../partitions</c>), so each builder returns
/// <see langword="null"/> when there is nothing to send.
/// </remarks>
public static class ActorAccessChanges
{
    public static PermissionsChangeDto? Permissions(ActorAccessModel original, ActorAccessModel edited)
    {
        var added = edited.Permissions.Except(original.Permissions).Order().ToList();
        var removed = original.Permissions.Except(edited.Permissions).Order().ToList();

        return added.Count == 0 && removed.Count == 0
            ? null
            : new PermissionsChangeDto
            {
                PermissionsToGrant = added.Select(p => (int?)p).ToList(),
                PermissionsToRemove = removed.Select(p => (int?)p).ToList()
            };
    }

    public static PartitionsChangeDto? Partitions(ActorAccessModel original, ActorAccessModel edited)
    {
        var (add, remove) = Diff(original.Partitions, edited.Partitions);
        var (addAccess, removeAccess) = Diff(original.PartitionAccesses, edited.PartitionAccesses);

        return add.Count + remove.Count + addAccess.Count + removeAccess.Count == 0
            ? null
            : new PartitionsChangeDto
            {
                PartitionsToAdd = add,
                PartitionsToRemove = remove,
                // Access type and explicit deny are set in the dedicated access editor; here a newly
                // granted access defaults to read and write.
                PartitionAccessesToSet = addAccess
                    .Select(g => new PartitionAccessChange { PartitionGuid = g, AccessType = 2, Deny = false })
                    .ToList(),
                PartitionAccessesToRemove = removeAccess
            };
    }

    private static (List<Guid?> Add, List<Guid?> Remove) Diff(
        IEnumerable<NamedReference> original, IEnumerable<NamedReference> edited)
    {
        var before = original.Select(p => p.Guid).ToHashSet();
        var after = edited.Select(p => p.Guid).ToHashSet();

        return (
            after.Except(before).Select(g => (Guid?)g).ToList(),
            before.Except(after).Select(g => (Guid?)g).ToList());
    }
}

using System.Globalization;

namespace Fargo.Web.Partitions;

/// <summary>
/// The partitions the user can see, nested under their parents.
/// </summary>
/// <remarks>
/// <para>
/// A partition whose parent the user cannot see is a root. Access flows down the tree, so for a user without access
/// to the global partition the roots are the partitions granted to them.
/// </para>
/// <para>
/// Siblings are sorted by name in the current culture. A cycle in the data (which the API forbids) does not loop:
/// each partition is placed once, and the partitions of a detached cycle become roots.
/// </para>
/// </remarks>
public sealed class PartitionTree
{
    private readonly Dictionary<Guid, PartitionItem> byGuid;
    private readonly Dictionary<Guid, List<PartitionItem>> children = [];
    private readonly Dictionary<Guid, Guid> parentOf = [];
    private readonly List<PartitionItem> roots = [];

    public PartitionTree(IEnumerable<PartitionItem> partitions)
    {
        byGuid = [];

        foreach (var partition in partitions)
        {
            byGuid[partition.Guid] = partition;
        }

        var comparer = StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: true);
        var placed = new HashSet<Guid>();

        void Place(PartitionItem partition)
        {
            placed.Add(partition.Guid);

            if (!children.TryGetValue(partition.Guid, out var list))
            {
                return;
            }

            list.Sort((a, b) => comparer.Compare(a.Name, b.Name));
            list.RemoveAll(child => placed.Contains(child.Guid));

            foreach (var child in list)
            {
                parentOf[child.Guid] = partition.Guid;
                Place(child);
            }
        }

        foreach (var partition in byGuid.Values)
        {
            if (partition.ParentGuid is { } parent && parent != partition.Guid && byGuid.ContainsKey(parent))
            {
                (children.TryGetValue(parent, out var list) ? list : children[parent] = []).Add(partition);
            }
        }

        var candidates = byGuid.Values
            .Where(p => p.ParentGuid is not { } parent || parent == p.Guid || !byGuid.ContainsKey(parent))
            .OrderBy(p => p.Name, comparer)
            .ToList();

        foreach (var root in candidates)
        {
            roots.Add(root);
            Place(root);
        }

        // What is left is only reachable through a cycle: show it at the root rather than lose it.
        foreach (var partition in byGuid.Values.Where(p => !placed.Contains(p.Guid)).OrderBy(p => p.Name, comparer).ToList())
        {
            if (!placed.Contains(partition.Guid))
            {
                roots.Add(partition);
                Place(partition);
            }
        }
    }

    public static PartitionTree Empty { get; } = new([]);

    public int Count => byGuid.Count;

    public IReadOnlyList<PartitionItem> Roots => roots;

    public bool Contains(Guid guid) => byGuid.ContainsKey(guid);

    public PartitionItem? Find(Guid guid) => byGuid.GetValueOrDefault(guid);

    public IReadOnlyList<PartitionItem> ChildrenOf(Guid guid)
        => children.TryGetValue(guid, out var list) ? list : [];

    /// <summary>The visible parent of a partition, or <see langword="null"/> for a root.</summary>
    public PartitionItem? VisibleParentOf(Guid guid)
        => parentOf.TryGetValue(guid, out var parent) ? byGuid[parent] : null;

    /// <summary>
    /// The visible ancestors of a partition, from its root down to its parent. Empty for a root.
    /// </summary>
    public IReadOnlyList<PartitionItem> AncestorsOf(Guid guid)
    {
        var path = new List<PartitionItem>();

        for (var current = VisibleParentOf(guid); current is not null; current = VisibleParentOf(current.Guid))
        {
            path.Add(current);
        }

        path.Reverse();

        return path;
    }

    /// <summary>
    /// The partitions below a partition, at any depth. A partition cannot move under one of them.
    /// </summary>
    public IReadOnlySet<Guid> DescendantsOf(Guid guid)
    {
        var result = new HashSet<Guid>();
        var pending = new Stack<Guid>([guid]);

        while (pending.TryPop(out var current))
        {
            foreach (var child in ChildrenOf(current))
            {
                if (result.Add(child.Guid))
                {
                    pending.Push(child.Guid);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// The names from the root to the partition, for telling apart partitions with the same name.
    /// </summary>
    public string PathText(Guid guid, string separator = " / ")
        => Find(guid) is { } partition
            ? string.Join(separator, AncestorsOf(guid).Select(p => p.Name).Append(partition.Name))
            : string.Empty;

    /// <summary>
    /// The partitions whose name or description contains <paramref name="search"/>, and the ancestors that lead to
    /// them, which the tree shows open. Every partition when the search is empty.
    /// </summary>
    public PartitionTreeFilter Filter(string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return new PartitionTreeFilter(null, new HashSet<Guid>(byGuid.Keys), new HashSet<Guid>());
        }

        var text = search.Trim();
        var compare = CultureInfo.CurrentCulture.CompareInfo;

        bool Matches(string? value)
            => value is not null && compare.IndexOf(value, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

        var matches = byGuid.Values.Where(p => Matches(p.Name) || Matches(p.Description)).Select(p => p.Guid).ToHashSet();
        var visible = new HashSet<Guid>(matches);
        var open = new HashSet<Guid>();

        foreach (var match in matches)
        {
            foreach (var ancestor in AncestorsOf(match))
            {
                visible.Add(ancestor.Guid);
                open.Add(ancestor.Guid);
            }
        }

        return new PartitionTreeFilter(matches, visible, open);
    }
}

/// <param name="Matches">The partitions that match the search, or <see langword="null"/> without a search.</param>
/// <param name="Visible">The partitions to show: the matches and their ancestors.</param>
/// <param name="Open">The ancestors of the matches, shown open so the matches are in sight.</param>
public sealed record PartitionTreeFilter(IReadOnlySet<Guid>? Matches, IReadOnlySet<Guid> Visible, IReadOnlySet<Guid> Open)
{
    public bool IsSearch => Matches is not null;

    public bool IsMatch(Guid guid) => Matches?.Contains(guid) ?? false;
}

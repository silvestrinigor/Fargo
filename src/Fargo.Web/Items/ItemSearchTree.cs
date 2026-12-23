namespace Fargo.Web.Items;

/// <summary>
/// Places the items a search matched where they are in the tree: inside the containers that hold them, up to an item in
/// no container or up to a container the user cannot see.
/// </summary>
public static class ItemSearchTree
{
    /// <summary>The deepest nesting climbed, so a broken containment chain cannot loop.</summary>
    public const int MaxDepth = 32;

    /// <summary>
    /// The containers to read next: the parent of every known item whose parent is neither known nor already found
    /// restricted.
    /// </summary>
    public static IReadOnlyList<Guid> MissingParents(IEnumerable<ItemListItem> known, IReadOnlySet<Guid> restricted)
    {
        var items = known.DistinctBy(i => i.Guid).ToDictionary(i => i.Guid);

        return [.. items.Values
            .Where(i => i.ParentGuid is { } parent && !items.ContainsKey(parent) && !restricted.Contains(parent))
            .Select(i => i.ParentGuid!.Value)
            .Distinct()];
    }

    /// <summary>
    /// Nests the items under their containers. An item whose container is not among them (it is in no container, or the
    /// user cannot see its container) is a root. Every container holding an item is listed in <see cref="Placement.Open"/>.
    /// </summary>
    public static Placement Place(IEnumerable<ItemListItem> items)
    {
        var nodes = items.DistinctBy(i => i.Guid).ToList();
        var guids = nodes.Select(n => n.Guid).ToHashSet();
        var roots = new List<ItemListItem>();
        var children = new Dictionary<Guid, List<ItemListItem>>();

        foreach (var node in nodes)
        {
            if (node.ParentGuid is { } parent && guids.Contains(parent))
            {
                if (!children.TryGetValue(parent, out var level))
                {
                    level = children[parent] = [];
                }

                level.Add(node);
            }
            else
            {
                roots.Add(node);
            }
        }

        return new Placement(
            roots,
            children.ToDictionary(c => c.Key, c => (IReadOnlyList<ItemListItem>)c.Value),
            children.Keys.ToHashSet());
    }

    /// <param name="Roots">The items shown at the top.</param>
    /// <param name="Children">The items shown inside each container, by container.</param>
    /// <param name="Open">The containers shown open, so the matches inside them are in sight.</param>
    public sealed record Placement(
        IReadOnlyList<ItemListItem> Roots,
        IReadOnlyDictionary<Guid, IReadOnlyList<ItemListItem>> Children,
        IReadOnlySet<Guid> Open);
}

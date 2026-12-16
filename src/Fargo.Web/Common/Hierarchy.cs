using System.Globalization;

namespace Fargo.Web.Common;

/// <summary>
/// Entities nested under their parents, such as user groups, built from a flat list.
/// </summary>
/// <remarks>
/// An entity whose parent is not in the list is a root, so a user who cannot see a parent still sees its children.
/// Siblings are sorted by name in the current culture. A cycle in the data does not loop: each entity is placed once,
/// and the entities of a detached cycle become roots.
/// </remarks>
public sealed class Hierarchy<T>
    where T : class
{
    private readonly Dictionary<Guid, T> byGuid = [];
    private readonly Dictionary<Guid, List<T>> children = [];
    private readonly Dictionary<Guid, Guid> parentOf = [];
    private readonly List<T> roots = [];
    private readonly Func<T, Guid> key;

    public Hierarchy(IEnumerable<T> entities, Func<T, Guid> key, Func<T, Guid?> parent, Func<T, string> name)
    {
        this.key = key;

        foreach (var entity in entities)
        {
            byGuid[key(entity)] = entity;
        }

        var comparer = StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: true);
        var placed = new HashSet<Guid>();

        void Place(T entity)
        {
            var guid = key(entity);

            placed.Add(guid);

            if (!children.TryGetValue(guid, out var list))
            {
                return;
            }

            list.Sort((a, b) => comparer.Compare(name(a), name(b)));
            list.RemoveAll(child => placed.Contains(key(child)));

            foreach (var child in list)
            {
                parentOf[key(child)] = guid;
                Place(child);
            }
        }

        bool HasVisibleParent(T entity)
            => parent(entity) is { } p && p != key(entity) && byGuid.ContainsKey(p);

        foreach (var entity in byGuid.Values.Where(HasVisibleParent))
        {
            var p = parent(entity)!.Value;

            (children.TryGetValue(p, out var list) ? list : children[p] = []).Add(entity);
        }

        foreach (var root in byGuid.Values.Where(e => !HasVisibleParent(e)).OrderBy(name, comparer).ToList())
        {
            roots.Add(root);
            Place(root);
        }

        // What is left is only reachable through a cycle: show it at the root rather than lose it.
        foreach (var entity in byGuid.Values.OrderBy(name, comparer).ToList())
        {
            if (!placed.Contains(key(entity)))
            {
                roots.Add(entity);
                Place(entity);
            }
        }
    }

    public int Count => byGuid.Count;

    public IReadOnlyList<T> Roots => roots;

    public IEnumerable<T> All => byGuid.Values;

    public bool Contains(Guid guid) => byGuid.ContainsKey(guid);

    public T? Find(Guid guid) => byGuid.GetValueOrDefault(guid);

    public IReadOnlyList<T> ChildrenOf(Guid guid) => children.TryGetValue(guid, out var list) ? list : [];

    /// <summary>The visible parent, or <see langword="null"/> for a root.</summary>
    public T? VisibleParentOf(Guid guid) => parentOf.TryGetValue(guid, out var parent) ? byGuid[parent] : null;

    /// <summary>The visible ancestors, from the root down to the parent. Empty for a root.</summary>
    public IReadOnlyList<T> AncestorsOf(Guid guid)
    {
        var path = new List<T>();

        for (var current = VisibleParentOf(guid); current is not null; current = VisibleParentOf(key(current)))
        {
            path.Add(current);
        }

        path.Reverse();

        return path;
    }

    /// <summary>The entities below one, at any depth. An entity cannot move under one of them.</summary>
    public IReadOnlySet<Guid> DescendantsOf(Guid guid)
    {
        var result = new HashSet<Guid>();
        var pending = new Stack<Guid>([guid]);

        while (pending.TryPop(out var current))
        {
            foreach (var child in ChildrenOf(current))
            {
                if (result.Add(key(child)))
                {
                    pending.Push(key(child));
                }
            }
        }

        return result;
    }

    /// <summary>Every entity in tree order: each one followed by its children.</summary>
    public IEnumerable<T> InTreeOrder()
    {
        var pending = new Stack<T>(roots.AsEnumerable().Reverse());

        while (pending.TryPop(out var entity))
        {
            yield return entity;

            foreach (var child in ChildrenOf(key(entity)).Reverse())
            {
                pending.Push(child);
            }
        }
    }
}

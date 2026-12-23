namespace Fargo.Web.Entities;

/// <summary>
/// The filters chosen in the Entities explorer: which kinds, which partitions and the search text to list. Empty
/// means no restriction.
/// </summary>
/// <param name="Types">The API <c>EntityType</c> numbers to list; empty lists every readable kind.</param>
/// <param name="PartitionGuids">The partitions to list from; empty lists every partition the user can access.</param>
/// <param name="Search">The search text, or <see langword="null"/> for no text filter.</param>
public sealed record EntityFilter(
    IReadOnlyCollection<int> Types,
    IReadOnlyCollection<Guid> PartitionGuids,
    string? Search = null)
{
    public static readonly EntityFilter All = new([], []);
}

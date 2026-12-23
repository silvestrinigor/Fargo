namespace Fargo.Web.Entities;

/// <summary>
/// The filters chosen in the Entities explorer: which kinds and which partitions to list. Empty means no restriction.
/// </summary>
/// <param name="Types">The API <c>EntityType</c> numbers to list; empty lists every readable kind.</param>
/// <param name="PartitionGuids">The partitions to list from; empty lists every partition the user can access.</param>
public sealed record EntityFilter(IReadOnlyCollection<int> Types, IReadOnlyCollection<Guid> PartitionGuids)
{
    public static readonly EntityFilter All = new([], []);
}

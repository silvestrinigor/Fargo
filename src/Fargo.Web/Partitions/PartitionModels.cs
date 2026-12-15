namespace Fargo.Web.Partitions;

/// <summary>
/// One partition as the tree and the details show it.
/// </summary>
/// <param name="ParentGuid">
/// The parent partition, or <see langword="null"/> for the global partition. The parent may be a partition the user
/// cannot see.
/// </param>
public sealed record PartitionItem(Guid Guid, string Name, string? Description, Guid? ParentGuid, bool IsGlobal);

/// <summary>
/// One request of a partition save.
/// </summary>
public enum PartitionSavePart
{
    Fields,
    Parent
}

/// <summary>
/// The outcome of a partition save.
/// </summary>
/// <param name="Saved">The parts the API accepted, in the order they were sent.</param>
/// <param name="Failed">The part that failed and stopped the save, or <see langword="null"/> when all were saved.</param>
public sealed record PartitionSaveResult(IReadOnlyList<PartitionSavePart> Saved, PartitionSavePart? Failed, Exception? Error)
{
    public bool Success => Failed is null;
}

/// <summary>
/// The topics of the partition details and of its edit form.
/// </summary>
public static class PartitionTabs
{
    public const string General = "general";

    public const string Hierarchy = "hierarchy";
}

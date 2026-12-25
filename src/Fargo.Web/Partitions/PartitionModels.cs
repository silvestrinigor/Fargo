using Fargo.Web.Common;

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
/// A request to move a partition under a new parent, raised when the user drops it onto another partition in the tree.
/// </summary>
public sealed record PartitionMoveRequest(Guid PartitionGuid, Guid NewParentGuid);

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

    public const string Entities = "entities";

    public const string History = "history";
}

/// <summary>
/// The kinds of entity the Entities topic of a partition lists.
/// </summary>
public enum PartitionEntityKind
{
    Article,
    Item,
    User,
    UserGroup,
    ServiceAccount,
    SupplyOrder
}

/// <summary>
/// One entity placed in a partition, as its row in the Entities topic shows it.
/// </summary>
/// <param name="Title">
/// The name of the entity. For an item, the name of its article, which <paramref name="TitleState"/> may mark as
/// restricted.
/// </param>
/// <param name="Detail">A second line, such as the full name of a user.</param>
/// <param name="ItemStatus">For an item, the <c>ItemStatus</c> number of the API contract.</param>
/// <param name="Href">The page of the entity, when Fargo.Web has one.</param>
/// <param name="ArticleType">For an article, or an item through its article, the <c>ArticleType</c> number that picks the icon.</param>
public sealed record PartitionEntityRow(
    Guid Guid,
    PartitionEntityKind Kind,
    string? Title,
    ReferenceState TitleState,
    string? Detail = null,
    bool Inactive = false,
    bool Admin = false,
    int? ItemStatus = null,
    DateTimeOffset? ExpiresAt = null,
    string? Href = null,
    int? ArticleType = null);

/// <summary>One page of the entities of a partition.</summary>
public sealed record PartitionEntityPage(IReadOnlyList<PartitionEntityRow> Rows, int TotalCount, bool HasNextPage);

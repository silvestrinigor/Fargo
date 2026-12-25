using Fargo.Web.Common;

namespace Fargo.Web.Items;

/// <summary>
/// One item as the tree and the lists show it. An item may have a name of its own (<see cref="Name"/>); without one it
/// is shown by its article and <see cref="ShortId"/>.
/// </summary>
/// <param name="Name">The item's own name, or <see langword="null"/> when it has none.</param>
/// <param name="Status">The <c>ItemStatus</c> number of the API contract: 1 active, 2 lost, 3 consumed.</param>
public sealed record ItemListItem(
    Guid Guid,
    Guid ArticleGuid,
    Guid? ParentGuid,
    bool IsContainer,
    bool IsFixed,
    int Status,
    DateTimeOffset? ProducedAt,
    DateTimeOffset? ExpiresAt,
    string? Name = null)
{
    public string ShortId => Identifiers.Short(Guid);

    public bool IsLost => Status == ItemStatuses.Lost;

    public bool IsExpired(DateTimeOffset now) => ExpiresAt is { } at && at <= now;
}

/// <summary>One page of items.</summary>
public sealed record ItemPage(IReadOnlyList<ItemListItem> Items, int TotalCount, bool HasNextPage);

/// <summary>
/// A request to move an item into a container, raised when the user drops it onto a container in the tree. Without a
/// container the item was dropped on the top level and is taken out of its container.
/// </summary>
public sealed record ItemMoveRequest(Guid ItemGuid, string ItemLabel, Guid? ContainerGuid, string? ContainerLabel);

/// <summary>
/// What a list of items asks for. <paramref name="ParentContainer"/> lists the items inside one container;
/// <paramref name="RootsOnly"/> the items in no container.
/// </summary>
/// <param name="Search">Matched against the name of the item. An item without a name never matches.</param>
/// <param name="Status">An <c>ItemStatus</c> number, or <see langword="null"/> for every status.</param>
/// <param name="ArticleGuid">Only the items of this article.</param>
/// <param name="Guids">Only these items, such as the containers above a search match.</param>
public sealed record ItemQuery(
    string? Search = null,
    int? Status = null,
    Guid? ParentContainer = null,
    bool RootsOnly = false,
    Guid? ArticleGuid = null,
    IReadOnlyCollection<Guid>? Guids = null);

/// <summary>
/// The article of an item, as the item rows show it.
/// </summary>
/// <param name="Type">The <c>ArticleType</c> number; <see langword="null"/> when the article is not available.</param>
public sealed record ItemArticle(Guid Guid, ReferenceState State, string? Name = null, int? Type = null, int? TrackingMode = null)
{
    public static ItemArticle Loading(Guid guid) => new(guid, ReferenceState.Loading);
}

/// <param name="Name">The item's own name, or <see langword="null"/> when it has none.</param>
/// <param name="Description">The item's own note, or <see langword="null"/> when it has none.</param>
/// <param name="InsideLostContainer">The item is in a container that is lost, so it is lost with it.</param>
public sealed record ItemDetails(
    Guid Guid,
    Guid ArticleGuid,
    Guid? ParentGuid,
    bool IsContainer,
    bool IsFixed,
    int Status,
    DateTimeOffset? ProducedAt,
    DateTimeOffset? ExpiresAt,
    bool InsideLostContainer,
    string? Name,
    string? Description,
    IReadOnlyList<NamedReference> Partitions)
{
    public string ShortId => Identifiers.Short(Guid);

    public bool IsLost => Status == ItemStatuses.Lost;

    public ItemListItem AsListItem() => new(Guid, ArticleGuid, ParentGuid, IsContainer, IsFixed, Status, ProducedAt, ExpiresAt, Name);
}

/// <summary>How much of an article a container holds, at any depth.</summary>
public sealed record ContainerInventoryLine(Guid ArticleGuid, double Count);

/// <summary>
/// The mass and volume a container holds and can hold. The measures keep the API text, such as "2.5 kg".
/// </summary>
/// <param name="MassPercent">The share of the maximum mass in use, or <see langword="null"/> without a maximum.</param>
/// <param name="MassLost">The mass of what is lost inside. It takes no capacity, so it is not part of the used mass.</param>
public sealed record ContainerUsage(
    string? MassUsed,
    string? MassMaximum,
    double? MassPercent,
    string? VolumeUsed,
    string? VolumeMaximum,
    double? VolumePercent,
    bool HasItemsWithoutMass,
    bool HasItemsWithoutVolume,
    string? MassLost = null,
    string? VolumeLost = null);

/// <summary>
/// The topics of the item details and of its edit form.
/// </summary>
public static class ItemTabs
{
    public const string General = "general";

    public const string Location = "location";

    public const string Contents = "contents";

    public const string Partitions = "partitions";

    public const string History = "history";

    /// <summary>The topics the edit form has; the others change through their own actions.</summary>
    public static readonly IReadOnlyList<string> Editable = [General, Partitions];
}

/// <summary>
/// The <c>ItemStatus</c> numbers of the API contract.
/// </summary>
public static class ItemStatuses
{
    public const int Active = 1;

    public const int Lost = 2;

    public const int Consumed = 3;

    public static readonly IReadOnlyList<int> All = [Active, Lost, Consumed];
}

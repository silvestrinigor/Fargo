namespace Fargo.Web.Articles;

/// <summary>
/// One row of the article list.
/// </summary>
/// <param name="Type">The <c>ArticleType</c> number of the API contract.</param>
public sealed record ArticleListItem(Guid Guid, string Name, string? Description, bool IsActive, int? Type);

/// <summary>
/// One page of the article list, in the order the API returned it.
/// </summary>
public sealed record ArticleListPage(IReadOnlyList<ArticleListItem> Items, int TotalCount, bool HasNextPage);

/// <summary>
/// An entity shown by name.
/// </summary>
/// <param name="Name"><see langword="null"/> while the name is still being read.</param>
public sealed record NamedReference(Guid Guid, string? Name);

/// <summary>
/// Another article that an article refers to, with the quantity when the relation has one.
/// </summary>
/// <param name="Name"><see langword="null"/> while the name is still being read.</param>
public sealed record ArticleReference(Guid Guid, string? Name, string? Quantity);

public sealed record ArticleContainerInfo(
    string? MaxMass,
    string? MaxVolume,
    IReadOnlyList<ArticleReference> AllowedArticles);

public sealed record ArticleDetails(
    Guid Guid,
    string Name,
    string? Description,
    string? ExternalId,
    bool IsActive,
    int? Type,
    string TypeLabel,
    string TrackingLabel,
    string? Mass,
    string? ShelfLife,
    string? Dimension,
    int? UnitValueScore,
    IReadOnlyList<NamedReference> Partitions,
    ArticleReference? PackOf,
    ArticleReference? VariationOf,
    IReadOnlyList<ArticleReference> KitComponents,
    ArticleContainerInfo? Container);

public sealed record ArticleStock(
    double? Active,
    double? Lost,
    string? ActiveMass,
    string? ActiveVolume,
    string? LostMass,
    string? LostVolume);
/// <summary>
/// What the details pane shows.
/// </summary>
public enum DetailsState
{
    /// <summary>No article is selected.</summary>
    Empty,
    Loading,
    Ready,
    NotFound,
    Forbidden,
    Error
}
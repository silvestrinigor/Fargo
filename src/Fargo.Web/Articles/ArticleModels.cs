using Fargo.Web.Common;

namespace Fargo.Web.Articles;

/// <summary>
/// One row of the article list.
/// </summary>
/// <param name="Type">The <c>ArticleType</c> number of the API contract.</param>
/// <param name="TrackingMode">The <c>ArticleTrackingMode</c> number of the API contract.</param>
public sealed record ArticleListItem(
    Guid Guid,
    string Name,
    string? Description,
    bool IsActive,
    int? Type,
    int? TrackingMode = null);

/// <summary>
/// One page of the article list, in the order the API returned it.
/// </summary>
public sealed record ArticleListPage(IReadOnlyList<ArticleListItem> Items, int TotalCount, bool HasNextPage);

/// <summary>
/// Another article that an article refers to, with the quantity when the relation has one.
/// </summary>
/// <param name="Name">Set when <paramref name="State"/> is <see cref="ReferenceState.Available"/>.</param>
public sealed record ArticleReference(
    Guid Guid,
    string? Name,
    string? Quantity,
    ReferenceState State = ReferenceState.Loading);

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
    string? Color,
    int? Type,
    int? TrackingMode,
    string? Mass,
    string? ShelfLife,
    string? Dimension,
    ArticleLengths Lengths,
    int? UnitValueScore,
    IReadOnlyList<NamedReference> Partitions,
    ArticleReference? PackOf,
    ArticleReference? VariationOf,
    IReadOnlyList<ArticleReference> KitComponents,
    ArticleContainerInfo? Container);

/// <summary>
/// The three lengths of an article as the API writes them, for example "10 cm". Each can be unset.
/// </summary>
public sealed record ArticleLengths(string? X, string? Y, string? Z);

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
/// <summary>
/// One request of an article save.
/// </summary>
public enum ArticleSavePart
{
    Fields,
    Partitions
}

/// <summary>
/// The outcome of an article save.
/// </summary>
/// <param name="Saved">The parts the API accepted, in the order they were sent.</param>
/// <param name="Failed">The part that failed and stopped the save, or <see langword="null"/> when all were saved.</param>
public sealed record ArticleSaveResult(IReadOnlyList<ArticleSavePart> Saved, ArticleSavePart? Failed, Exception? Error)
{
    public bool Success => Failed is null;
}

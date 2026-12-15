using System.ComponentModel.DataAnnotations;
using Fargo.Client.Models;
using Fargo.Web.Common;

namespace Fargo.Web.Articles;

/// <summary>
/// The fields asked when creating a default article. The limits match the API contract.
/// </summary>
/// <remarks>
/// Only what matters at creation: the name, the external id, and what cannot be changed later (tracking mode,
/// color). Partitions are optional. Everything else is set afterwards by editing the article.
/// </remarks>
public sealed class ArticleCreateModel
{
    public const int EntityTracking = 1;

    public const int EventTracking = 2;

    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100, ErrorMessage = "Name can have at most 100 characters.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(128, ErrorMessage = "External id can have at most 128 characters.")]
    public string? ExternalId { get; set; }

    /// <summary>The <c>ArticleTrackingMode</c> number: <see cref="EntityTracking"/> or <see cref="EventTracking"/>.</summary>
    [Range(EntityTracking, EventTracking, ErrorMessage = "Choose how the stock is tracked.")]
    public int TrackingMode { get; set; } = EntityTracking;

    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Write the color as # and six hexadecimal digits, for example #1A2B3C.")]
    public string? Color { get; set; }

    /// <summary>Empty leaves the choice to the API, which uses the creator's own partitions.</summary>
    public List<NamedReference> Partitions { get; set; } = [];

    /// <summary>
    /// Whether anything was entered, so leaving the form should ask first. The default tracking mode does not count.
    /// </summary>
    public bool HasInput
        => !string.IsNullOrWhiteSpace(Name) || !string.IsNullOrWhiteSpace(ExternalId)
            || TrackingMode != EntityTracking || !string.IsNullOrWhiteSpace(Color) || Partitions.Count > 0;
}

/// <summary>
/// Builds the request that creates a default article. Empty optional fields are left out, so the API applies its
/// defaults.
/// </summary>
public static class ArticleCreateRequestBuilder
{
    public static ArticleCreateDto Build(ArticleCreateModel model) => new()
    {
        Name = model.Name.Trim(),
        ExternalId = Text(model.ExternalId),
        TrackingMode = model.TrackingMode,
        Color = Text(model.Color)?.ToUpperInvariant(),
        PartitionsToAdd = model.Partitions.Count == 0
            ? null
            : model.Partitions.Select(p => (Guid?)p.Guid).ToList()
    };

    private static string? Text(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
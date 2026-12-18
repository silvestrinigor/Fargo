using Fargo.Client.Models;
using Fargo.Web.Common;
using Fargo.Web.Resources;
using System.ComponentModel.DataAnnotations;

namespace Fargo.Web.Articles;

/// <summary>
/// An article chosen in the create form, for example the source of a pack or a kit component.
/// </summary>
/// <param name="TrackingMode">The <c>ArticleTrackingMode</c> number, to check the rules that depend on it.</param>
public sealed record ArticlePick(Guid Guid, string Name, int? Type, int? TrackingMode);

/// <summary>One component of a new kit.</summary>
public sealed class KitLine(ArticlePick article)
{
    public ArticlePick Article { get; } = article;

    public double? Quantity { get; set; } = 1;
}

/// <summary>One article a new container accepts, with an optional limit.</summary>
public sealed class AllowedLine(ArticlePick article)
{
    public ArticlePick Article { get; } = article;

    /// <summary>Only for an entity-tracked article; <see langword="null"/> means no limit.</summary>
    public double? MaxQuantity { get; set; }
}

/// <summary>
/// The fields asked when creating an article of any type. The limits match the API contract.
/// </summary>
/// <remarks>
/// Only what matters at creation: the type, the name, the external id, what the type is built from, and the
/// tracking mode for a default article, which cannot be changed later. Partitions are optional. Everything else,
/// color included, is set afterwards by editing the article.
/// </remarks>
public sealed class ArticleCreateModel : IValidatableObject
{
    public const int DefaultType = 1;
    public const int VariationType = 2;
    public const int PackType = 3;
    public const int KitType = 4;
    public const int ContainerType = 5;

    public const int EntityTracking = 1;
    public const int EventTracking = 2;

    /// <summary>The <c>ArticleType</c> number.</summary>
    public int Type { get; set; } = DefaultType;

    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameRequired))]
    [StringLength(100, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameTooLong))]
    public string Name { get; set; } = string.Empty;

    [StringLength(128, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.ExternalIdTooLong))]
    public string? ExternalId { get; set; }

    /// <summary>Only for a default article; the other types are tracked like what they are built from.</summary>
    [Range(EntityTracking, EventTracking, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.TrackingModeRequired))]
    public int TrackingMode { get; set; } = EntityTracking;

    /// <summary>The article a variation or a pack is built from.</summary>
    public ArticlePick? Source { get; set; }

    /// <summary>How many units of <see cref="Source"/> one pack holds.</summary>
    public double? PackQuantity { get; set; }

    /// <summary>
    /// The <c>ArticleTrackingMode</c> number of a pack when it differs from its source; <see langword="null"/> makes
    /// the pack follow the source. Only an entity-tracked pack of an event-tracked source is allowed.
    /// </summary>
    public int? PackTrackingMode { get; set; }

    public List<KitLine> KitComponents { get; set; } = [];

    [Measure(MeasureKind.Mass)]
    public string? MaxMass { get; set; }

    [Measure(MeasureKind.Volume)]
    public string? MaxVolume { get; set; }

    public List<AllowedLine> AllowedArticles { get; set; } = [];

    /// <summary>Empty leaves the choice to the API, which uses the creator's own partitions.</summary>
    public List<NamedReference> Partitions { get; set; } = [];

    /// <summary>
    /// Whether anything was entered, so leaving the form should ask first. The defaults do not count.
    /// </summary>
    public bool HasInput
        => !string.IsNullOrWhiteSpace(Name) || !string.IsNullOrWhiteSpace(ExternalId)
            || Type != DefaultType || TrackingMode != EntityTracking || Source is not null
            || PackQuantity is not null || PackTrackingMode is not null || KitComponents.Count > 0 || AllowedArticles.Count > 0
            || !string.IsNullOrWhiteSpace(MaxMass) || !string.IsNullOrWhiteSpace(MaxVolume)
            || Partitions.Count > 0;

    /// <summary>The rules that span several fields, checked before the request is sent.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        switch (Type)
        {
            case VariationType when Source is null:
                yield return new(ValidationText.SourceVariationRequired, [nameof(Source)]);
                break;

            // A variation has no container part, so the API refuses a variation of a container.
            case VariationType when Source.Type == ContainerType:
                yield return new(ValidationText.VariationOfContainer, [nameof(Source)]);
                break;

            case PackType:
                if (Source is null)
                {
                    yield return new(ValidationText.SourcePackRequired, [nameof(Source)]);
                }

                if (PackQuantity is not > 0)
                {
                    yield return new(ValidationText.PackQuantityPositive, [nameof(PackQuantity)]);
                }
                else if (Source?.TrackingMode == EntityTracking && !IsWhole(PackQuantity.Value))
                {
                    yield return new(ValidationText.PackEntityQuantityWhole, [nameof(PackQuantity)]);
                }

                break;

            case KitType:
                if (KitComponents.Count == 0)
                {
                    yield return new(ValidationText.KitComponentsRequired, [nameof(KitComponents)]);
                }

                if (KitComponents.Any(c => c.Quantity is not > 0))
                {
                    yield return new(ValidationText.KitQuantityPositive, [nameof(KitComponents)]);
                }

                if (KitComponents.Any(c => c.Article.TrackingMode == EntityTracking && c.Quantity is { } q && !IsWhole(q)))
                {
                    yield return new(ValidationText.KitEntityQuantityWhole, [nameof(KitComponents)]);
                }

                if (KitComponents.Select(c => c.Article.TrackingMode).Distinct().Count() > 1)
                {
                    yield return new(ValidationText.KitSameTracking, [nameof(KitComponents)]);
                }

                break;

            case ContainerType:
                if (AllowedArticles.Any(a => a.MaxQuantity is not null && a.Article.TrackingMode != EntityTracking))
                {
                    yield return new(ValidationText.AllowedMaxQuantityEntityOnly, [nameof(AllowedArticles)]);
                }

                if (AllowedArticles.Any(a => a.MaxQuantity is <= 0))
                {
                    yield return new(ValidationText.AllowedMaxQuantityPositive, [nameof(AllowedArticles)]);
                }

                break;
        }
    }

    // Matches the API's rule: an entity-tracked article is counted in whole units.
    private static bool IsWhole(double value) => value % 1 == 0;
}

/// <summary>
/// The create request for one article type: the endpoint it goes to is chosen from <see cref="Type"/>.
/// </summary>
public sealed record ArticleCreateRequest(int Type, object Body);

/// <summary>
/// Builds the request that creates an article of the chosen type. Empty optional fields are left out, so the API
/// applies its defaults; fields of other types are ignored.
/// </summary>
public static class ArticleCreateRequestBuilder
{
    public static ArticleCreateRequest Build(ArticleCreateModel model)
    {
        var name = model.Name.Trim();
        var externalId = Text(model.ExternalId);
        var partitions = model.Partitions.Count == 0 ? null : model.Partitions.Select(p => (Guid?)p.Guid).ToList();

        object body = model.Type switch
        {
            ArticleCreateModel.VariationType => new ArticleCreateVariationDto
            {
                Name = name,
                ExternalId = externalId,
                FromArticleGuid = model.Source?.Guid,
                PartitionsToAdd = partitions
            },
            ArticleCreateModel.PackType => new ArticleCreatePackDto
            {
                Name = name,
                ExternalId = externalId,
                FromArticleGuid = model.Source?.Guid,
                Quantity = new Scalar { Double = model.PackQuantity },
                TrackingMode = model.PackTrackingMode,
                PartitionsToAdd = partitions
            },
            ArticleCreateModel.KitType => new ArticleCreateKitDto
            {
                Name = name,
                ExternalId = externalId,
                KitComponents = model.KitComponents
                    .Select(c => new ArticleKitComponentDto { ArticleGuid = c.Article.Guid, Quantity = new Scalar { Double = c.Quantity } })
                    .ToList(),
                PartitionsToAdd = partitions
            },
            ArticleCreateModel.ContainerType => new ArticleCreateContainerDto
            {
                Name = name,
                ExternalId = externalId,
                MaxMass = Text(model.MaxMass),
                MaxVolume = Text(model.MaxVolume),
                AllowedArticles = model.AllowedArticles.Count == 0
                    ? null
                    : model.AllowedArticles
                        .Select(a => new ArticleContainerAllowedArticleDto
                        {
                            ArticleGuid = a.Article.Guid,
                            MaxQuantity = a.MaxQuantity is { } max
                                ? new ArticleContainerAllowedArticleDto.ArticleContainerAllowedArticleDto_maxQuantity { Double = max }
                                : null
                        })
                        .ToList(),
                PartitionsToAdd = partitions
            },
            _ => new ArticleCreateDto
            {
                Name = name,
                ExternalId = externalId,
                TrackingMode = model.TrackingMode,
                PartitionsToAdd = partitions
            }
        };

        return new ArticleCreateRequest(model.Type, body);
    }

    private static string? Text(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

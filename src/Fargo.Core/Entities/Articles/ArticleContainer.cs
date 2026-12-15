using Fargo.Core.Common;
using Fargo.Core.Units;
using UnitsNet;

namespace Fargo.Core.Entities.Articles;

/// <summary>
/// Constraints on what an <see cref="Article"/> may contain when it is used as a container.
/// </summary>
public sealed class ArticleContainer
{
    public Guid ArticleGuid { get; private init; }

    public Article Article { get; private init; }

    /// <summary>
    /// <see langword="null"/> when no maximum mass applies.
    /// </summary>
    public Mass? MaxMass => MeasurementUnits.ToMass(maxMassValue, maxMassUnit);

    // Stored as a value and a MassUnitType; only the units in MeasurementUnits are accepted.
    private double? maxMassValue;

    private MassUnitType? maxMassUnit;

    /// <summary>
    /// The volume the direct contents may take, as the sum of their volumes (see
    /// <see cref="Article.Volume"/>). <see langword="null"/> when no maximum volume applies.
    /// </summary>
    public Volume? MaxVolume => MeasurementUnits.ToVolume(maxVolumeValue, maxVolumeUnit);

    private double? maxVolumeValue;

    private VolumeUnitType? maxVolumeUnit;

    /// <summary>
    /// The allow-list of articles, each with an optional maximum quantity.
    /// </summary>
    /// <remarks>
    /// Empty means any article may be inserted (subject to <see cref="MaxMass"/>); otherwise only
    /// the listed articles may be inserted.
    /// </remarks>
    public IReadOnlyCollection<ArticleContainerAllowedArticle> AllowedArticles => allowedArticles;

    private readonly List<ArticleContainerAllowedArticle> allowedArticles = [];

    // Required by EF Core.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    private ArticleContainer() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

    internal ArticleContainer(Article article)
    {
        ArgumentNullException.ThrowIfNull(article);

        Article = article;
        ArticleGuid = article.Guid;
    }

    /// <summary>
    /// Pass <see langword="null"/> to remove the constraint.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// <paramref name="maxMass"/> is less than or equal to zero, or its unit is not one of the defined mass units.
    /// </exception>
    internal void SetMaxMass(Mass? maxMass)
    {
        if (maxMass is not null && maxMass.Value <= Mass.Zero)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ArticleContainerMaxMassNotPositive,
                "The maximum mass of a container must be greater than zero.",
                FargoErrorType.InvalidOperation);
        }

        maxMassUnit = maxMass is { } mass ? MeasurementUnits.Of(mass.Unit).Type : null;
        maxMassValue = maxMass?.Value;
    }

    /// <summary>
    /// Pass <see langword="null"/> to remove the constraint.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// <paramref name="maxVolume"/> is less than or equal to zero, or its unit is not one of the defined volume units.
    /// </exception>
    internal void SetMaxVolume(Volume? maxVolume)
    {
        if (maxVolume is not null && maxVolume.Value <= Volume.Zero)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ArticleContainerMaxVolumeNotPositive,
                "The maximum volume of a container must be greater than zero.",
                FargoErrorType.InvalidOperation);
        }

        maxVolumeUnit = maxVolume is { } volume ? MeasurementUnits.Of(volume.Unit).Type : null;
        maxVolumeValue = maxVolume?.Value;
    }

    /// <summary>
    /// Adds an article to the allow-list. A <paramref name="maxQuantity"/> is only valid for an
    /// entity-tracked article; <see langword="null"/> means no cap.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is already in the allow-list, the container allows itself, or a maximum
    /// quantity is given for an article that is not entity-tracked.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="maxQuantity"/> is less than or equal to zero.
    /// </exception>
    internal void AddAllowedArticle(Article allowedArticle, Scalar? maxQuantity)
    {
        ArgumentNullException.ThrowIfNull(allowedArticle);

        allowedArticle.ThrowIfInactive("in a container's allowed articles");

        if (allowedArticles.Any(a => a.AllowedArticleGuid == allowedArticle.Guid))
        {
            throw new FargoCoreException(
                FargoErrorCodes.ArticleContainerAllowedArticleRepeated,
                $"The article '{allowedArticle.Guid}' is already in the container's allowed articles.",
                FargoErrorType.InvalidOperation);
        }

        allowedArticles.Add(new ArticleContainerAllowedArticle(this, allowedArticle, maxQuantity));
    }
}

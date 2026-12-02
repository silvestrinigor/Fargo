using Fargo.Core.Common;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Informations;
using System.Drawing;
using Fargo.Core.Units;
using UnitsNet;

namespace Fargo.Core.Entities.Articles;

/// <summary>
/// The definition of a product type, shared by its items; not a physical unit.
/// </summary>
/// <remarks>
/// Every article belongs to the global partition, which cannot be removed.
/// </remarks>
public class Article : Entity, IPartitionedGuidsReadOnly, IConcurrencyVersioned
{
    public required Name Name { get; set; }

    public Description Description { get; set; } = Description.Empty;

    public ArticleType ArticleType { get; private init; } = ArticleType.Default;

    /// <summary>
    /// Whether stock is tracked as individual items (<see cref="ArticleTrackingMode.Entity"/>)
    /// or as quantities recorded by movement events (<see cref="ArticleTrackingMode.Event"/>).
    /// </summary>
    public ArticleTrackingMode TrackingMode { get; private init; } = ArticleTrackingMode.Entity;

    /// <summary>
    /// An inactive article cannot get new items, creation events, variations, packs, kits, or container allow-list
    /// entries. Existing items and stock stay and can still be moved and deleted.
    /// </summary>
    public bool IsActive { get; private set; } = true;

    public TimeSpan? ShelfLife { get; set; }

    public const int MinUnitValueScore = 1;

    public const int MaxUnitValueScore = 10;

    /// <summary>
    /// An abstract relative value of one unit of the article, from <see cref="MinUnitValueScore"/> to
    /// <see cref="MaxUnitValueScore"/>. It may reflect money or any criterion the user chooses; it is not
    /// an operational priority. <see langword="null"/> when the user has not valued the article.
    /// </summary>
    public int? UnitValueScore { get; private set; }

    public Color? Color { get; set; }

    public ArticleBarcode Barcode { get; private init; }

    public ArticleDimension Dimension { get; private init; }

    /// <remarks>
    /// Stored as a value and a <see cref="MassUnitType"/>; only the units in <see cref="MeasurementUnits"/> are accepted.
    /// </remarks>
    /// <exception cref="FargoCoreException">Set to a unit that is not one of the defined mass units.</exception>
    public Mass? Mass
    {
        get => MeasurementUnits.ToMass(massValue, massUnit);
        private set
        {
            massUnit = value is { } mass ? MeasurementUnits.Of(mass.Unit).Type : null;
            massValue = value?.Value;
        }
    }

    private double? massValue;

    private MassUnitType? massUnit;

    /// <summary>
    /// <see langword="null"/> unless all three dimensions are set.
    /// </summary>
    public Volume? Volume => Dimension.X * Dimension.Y * Dimension.Z;

    /// <summary>
    /// The floor space one unit takes: its base, the first two dimensions multiplied. It ignores stacking and rotation.
    /// <see langword="null"/> unless the first two dimensions are set.
    /// </summary>
    public Area? Footprint => Dimension.X * Dimension.Y;

    /// <summary>
    /// <see langword="null"/> unless both the mass and the volume are known.
    /// </summary>
    public Density? Density => Mass / Volume;

    public ArticleVariation? Variation { get; private init; }

    public ArticlePack? Pack { get; private init; }

    public IReadOnlyCollection<ArticleKitComponent> KitComponents => kitComponents;

    private readonly List<ArticleKitComponent> kitComponents = [];

    public ArticleContainer? Container { get; private set; }

    public IReadOnlyCollection<ArticlePartition> Partitions => partitions;

    public IReadOnlyCollection<Guid> PartitionGuids => [.. partitions.Select(p => p.PartitionGuid)];

    private readonly List<ArticlePartition> partitions = [];

    private Article()
    {
        EntityType = EntityType.Article;

        Barcode = new ArticleBarcode(this);
        Dimension = new ArticleDimension(this);

        // Every article must belong to the global partition.
        partitions.Add(new ArticlePartition(this, FargoCoreWellKnowGuids.GlobalPartitionGuid));
    }

    private Article(Article variationFromArticle)
    : this()
    {
        Variation = new ArticleVariation(variationFromArticle, this);
        ArticleType = ArticleType.Variation;
    }

    private Article(Article packFromArticle, Scalar quantity)
    : this()
    {
        Pack = new ArticlePack(this, packFromArticle, quantity);
        ArticleType = ArticleType.Pack;
    }

    private Article(IReadOnlyCollection<(Article, Scalar)> components)
    : this()
    {
        foreach (var (article, quantity) in components)
        {
            kitComponents.Add(new ArticleKitComponent(this, article, quantity));
        }

        ArticleType = ArticleType.Kit;
    }

    private Article(bool isContainer)
    : this()
    {
        if (isContainer)
        {
            Container = new ArticleContainer(this);
            ArticleType = ArticleType.Container;
        }
        else
        {
            ArticleType = ArticleType.Default;
        }
    }

    public static Article NewArticle(Name name, ArticleTrackingMode trackingMode = ArticleTrackingMode.Entity)
    {
        var article = new Article
        {
            Name = name,
            ArticleType = ArticleType.Default,
            TrackingMode = trackingMode,
        };

        return article;
    }

    public static Article NewArticleVariation(Name name, Article fromArticle, ArticleTrackingMode trackingMode = ArticleTrackingMode.Entity)
    {
        var articleVariation = new Article(fromArticle)
        {
            Name = name,
            TrackingMode = trackingMode
        };

        return articleVariation;
    }

    public static Article NewArticlePack(Name name, Article fromArticle, Scalar quantity, ArticleTrackingMode trackingMode = ArticleTrackingMode.Entity)
    {
        var articlePack = new Article(fromArticle, quantity)
        {
            Name = name,
            TrackingMode = trackingMode,
        };

        return articlePack;
    }

    public static Article NewArticleKit(Name name, IReadOnlyCollection<(Article, Scalar)> kitComponents, ArticleTrackingMode trackingMode = ArticleTrackingMode.Entity)
    {
        var articleKit = new Article(kitComponents)
        {
            Name = name,
            TrackingMode = trackingMode
        };

        return articleKit;
    }

    /// <summary>
    /// Without allowed articles the container accepts any article; a <see langword="null"/>
    /// maximum means no limit.
    /// </summary>
    public static Article NewArticleContainer(
        Name name,
        Mass? maxMass = null,
        IReadOnlyCollection<(Article Article, Scalar? MaxQuantity)>? allowedArticles = null,
        Area? maxArea = null)
    {
        var articleContainer = new Article(isContainer: true)
        {
            Name = name,
        };

        articleContainer.Container!.SetMaxMass(maxMass);
        articleContainer.Container!.SetMaxArea(maxArea);

        if (allowedArticles is not null)
        {
            foreach (var (article, maxQuantity) in allowedArticles)
            {
                articleContainer.Container!.AddAllowedArticle(article, maxQuantity);
            }
        }

        return articleContainer;
    }

    /// <summary>
    /// Pass <see langword="null"/> to clear the score.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The score is outside <see cref="MinUnitValueScore"/> to <see cref="MaxUnitValueScore"/>.
    /// </exception>
    public void SetUnitValueScore(int? score)
    {
        if (score is { } value && (value < MinUnitValueScore || value > MaxUnitValueScore))
        {
            throw new FargoCoreException(
                $"The unit value score must be between {MinUnitValueScore} and {MaxUnitValueScore}.",
                FargoErrorType.InvalidOperation);
        }

        UnitValueScore = score;
    }

    /// <remarks>
    /// Idempotent.
    /// </remarks>
    public void Activate() => IsActive = true;

    /// <remarks>
    /// Idempotent.
    /// </remarks>
    public void Deactivate() => IsActive = false;

    /// <exception cref="FargoCoreException">The article is inactive.</exception>
    internal void ThrowIfInactive(string purpose)
    {
        if (!IsActive)
        {
            throw new FargoCoreException(
                $"Article '{Guid}' is inactive and cannot be used {purpose}.",
                FargoErrorType.InvalidOperation);
        }
    }

    public void SetMetrics(Mass? mass, Length? lengthX, Length? lengthY, Length? lengthZ)
    {
        Mass = mass;
        Dimension.SetDimensions(lengthX, lengthY, lengthZ);
    }

    /// <summary>
    /// Does nothing when the article already belongs to the partition.
    /// </summary>
    public void AddPartition(Partition partition)
    {
        ArgumentNullException.ThrowIfNull(partition);

        if (partitions.Any(p => p.PartitionGuid == partition.Guid))
        {
            return;
        }

        partitions.Add(new ArticlePartition(this, partition));
    }

    /// <summary>
    /// Does nothing when the article does not belong to the partition.
    /// </summary>
    /// <exception cref="FargoCoreException">The partition is the global partition, which every article must keep.</exception>
    public void RemovePartition(Guid partitionGuid)
    {
        if (partitionGuid == FargoCoreWellKnowGuids.GlobalPartitionGuid)
        {
            throw new FargoCoreException(
                $"The global partition '{FargoCoreWellKnowGuids.GlobalPartitionGuid}' is mandatory and cannot be removed from an article.",
                FargoErrorType.InvalidOperation);
        }

        partitions.RemoveAll(p => p.PartitionGuid == partitionGuid);
    }
}

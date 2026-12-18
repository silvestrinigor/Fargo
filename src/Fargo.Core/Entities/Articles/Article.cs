using Fargo.Core.Common;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Informations;
using Fargo.Core.Units;
using Fargo.Core.Exceptions.Articles;
using System.Drawing;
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

    /// <summary>
    /// <see langword="null"/> when the user has not valued the article.
    /// </summary>
    public UnitValueScore? UnitValueScore { get; private set; }

    public Color? Color { get; set; }

    /// <summary>
    /// The identifier of the article in another system, such as a barcode. Unique among articles;
    /// <see langword="null"/> when not set.
    /// </summary>
    public ExternalId? ExternalId { get; set; }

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
    /// The space one unit takes: its three dimensions multiplied. It ignores stacking and rotation.
    /// <see langword="null"/> unless all three dimensions are set.
    /// </summary>
    public Volume? Volume => Dimension.X * Dimension.Y * Dimension.Z;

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

        Dimension = new ArticleDimension(this);

        // Every article must belong to the global partition.
        partitions.Add(new ArticlePartition(this, FargoCoreWellKnowGuids.GlobalPartitionGuid));
    }

    private Article(Article variationFromArticle)
    : this()
    {
        Variation = new ArticleVariation(variationFromArticle, this);
        ArticleType = ArticleType.Variation;

        // A derived article is tracked the same way as its source.
        TrackingMode = variationFromArticle.TrackingMode;
    }

    private Article(Article packFromArticle, Scalar quantity, ArticleTrackingMode? trackingMode)
    : this()
    {
        Pack = new ArticlePack(this, packFromArticle, quantity);
        ArticleType = ArticleType.Pack;

        var mode = trackingMode ?? packFromArticle.TrackingMode;

        if (!Enum.IsDefined(mode))
        {
            throw new ArticleTrackingModeInvalidFargoCoreException(mode);
        }

        // A pack normally shares its source's tracking mode. The only allowed difference is an entity-tracked pack of
        // an event-tracked source, which turns bulk event stock into a countable pack item. The reverse, an
        // event-tracked pack of an entity-tracked source, is not allowed.
        var sameMode = mode == packFromArticle.TrackingMode;
        var entityPackOfEventSource = packFromArticle.TrackingMode == ArticleTrackingMode.Event
            && mode == ArticleTrackingMode.Entity;

        if (!sameMode && !entityPackOfEventSource)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ArticlePackTrackingModeNotAllowed,
                $"A {mode}-tracked pack of a {packFromArticle.TrackingMode}-tracked source is not allowed.",
                FargoErrorType.InvalidOperation);
        }

        TrackingMode = mode;
    }

    private Article(IReadOnlyCollection<(Article Article, Scalar Quantity)> components)
    : this()
    {
        ArticleType = ArticleType.Kit;

        if (components.Count == 0)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ArticleKitWithoutComponents,
                "A kit must have at least one component.",
                FargoErrorType.InvalidOperation);
        }

        // A kit is assembled from its components, so all of them, and the kit itself, share one tracking mode.
        var trackingMode = components.First().Article.TrackingMode;

        foreach (var (article, quantity) in components)
        {
            if (article.TrackingMode != trackingMode)
            {
                throw new FargoCoreException(
                    FargoErrorCodes.ArticleKitComponentsTrackedDifferently,
                    "All components of a kit must have the same tracking mode.",
                    FargoErrorType.InvalidOperation);
            }

            // Assembly counts the picked items per article against each component's quantity, so an article listed
            // twice could never be satisfied. Its quantities belong in one component.
            if (kitComponents.Any(c => c.FromArticleGuid == article.Guid))
            {
                throw new FargoCoreException(
                    FargoErrorCodes.ArticleKitComponentRepeated,
                    $"Article '{article.Guid}' appears more than once among the kit's components.",
                    FargoErrorType.InvalidOperation);
            }

            kitComponents.Add(new ArticleKitComponent(this, article, quantity));
        }

        TrackingMode = trackingMode;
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
        if (!Enum.IsDefined(trackingMode))
        {
            throw new ArticleTrackingModeInvalidFargoCoreException(trackingMode);
        }

        var article = new Article
        {
            Name = name,
            ArticleType = ArticleType.Default,
            TrackingMode = trackingMode,
        };

        return article;
    }

    /// <summary>
    /// The variation is tracked the same way as <paramref name="fromArticle"/>.
    /// </summary>
    /// <exception cref="FargoCoreException"><paramref name="fromArticle"/> is a container or is inactive.</exception>
    public static Article NewArticleVariation(Name name, Article fromArticle)
    {
        var articleVariation = new Article(fromArticle)
        {
            Name = name,
        };

        return articleVariation;
    }

    /// <summary>
    /// A pack normally shares the tracking mode of <paramref name="fromArticle"/>. Pass <paramref name="trackingMode"/>
    /// to make an entity-tracked pack of an event-tracked source, which converts bulk event stock into a countable
    /// pack item; the reverse is rejected. When <see langword="null"/> the pack follows its source.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The tracking mode combination is not allowed, or the source is entity-tracked and the quantity is fractional.
    /// </exception>
    public static Article NewArticlePack(Name name, Article fromArticle, Scalar quantity, ArticleTrackingMode? trackingMode = null)
    {
        var articlePack = new Article(fromArticle, quantity, trackingMode)
        {
            Name = name,
        };

        return articlePack;
    }

    /// <summary>
    /// The kit is tracked the same way as its components, which must all share one tracking mode.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// There are no components, they do not all have the same tracking mode, an article is listed twice, or an
    /// entity-tracked component has a fractional quantity.
    /// </exception>
    public static Article NewArticleKit(Name name, IReadOnlyCollection<(Article, Scalar)> kitComponents)
    {
        var articleKit = new Article(kitComponents)
        {
            Name = name,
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
        Volume? maxVolume = null)
    {
        var articleContainer = new Article(isContainer: true)
        {
            Name = name,
        };

        articleContainer.Container!.SetMaxMass(maxMass);

        articleContainer.Container!.SetMaxVolume(maxVolume);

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
    public void SetUnitValueScore(UnitValueScore? score)
        => UnitValueScore = score;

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
                FargoErrorCodes.ArticleInactive,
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
                FargoErrorCodes.ArticleGlobalPartitionRequired,
                $"The global partition '{FargoCoreWellKnowGuids.GlobalPartitionGuid}' is mandatory and cannot be removed from an article.",
                FargoErrorType.InvalidOperation);
        }

        partitions.RemoveAll(p => p.PartitionGuid == partitionGuid);
    }
}

using Fargo.Core.Entities.Articles;
using Fargo.Core.Informations;
using System.Drawing;
using UnitsNet;

namespace Fargo.Application.Dtos.Articles;

/// <param name="Variation">
/// Required when <paramref name="ArticleType"/> is <see cref="ArticleType.Variation"/>.
/// </param>
/// <param name="Pack">
/// Required when <paramref name="ArticleType"/> is <see cref="ArticleType.Pack"/>.
/// </param>
/// <param name="KitComponents">
/// Required when <paramref name="ArticleType"/> is <see cref="ArticleType.Kit"/>.
/// </param>
/// <param name="UnitValueScore">
/// From 1 to 10, an abstract relative value of one unit. <see langword="null"/> when not valued.
/// </param>
/// <param name="TrackingMode">
/// Defaults to entity-tracked. For a variation, pack or kit it is taken from the source article and must match it when given. Container articles are always entity-tracked regardless of this value.
/// </param>
public sealed record ArticleCreateDto(
    Name Name,
    Description? Description = null,
    ArticleType ArticleType = ArticleType.Default,
    ArticleVariationDto? Variation = null,
    ArticlePackDto? Pack = null,
    IReadOnlyCollection<ArticleKitComponentDto>? KitComponents = null,
    ArticleContainerDto? Container = null,
    TimeSpan? ShelfLife = null,
    UnitValueScore? UnitValueScore = null,
    Color? Color = null,
    Mass? Mass = null,
    ArticleDimensionDto? Dimension = null,
    ExternalId? ExternalId = null,
    ArticleTrackingMode? TrackingMode = null,
    IReadOnlyCollection<Guid>? PartitionsToAdd = null
);

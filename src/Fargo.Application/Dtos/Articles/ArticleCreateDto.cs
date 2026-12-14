using Fargo.Core.Entities.Articles;
using Fargo.Core.Informations;
using System.Drawing;
using UnitsNet;

namespace Fargo.Application.Dtos.Articles;

/// <summary>
/// Creates a plain (default) article. Variations, packs, kits and containers have their own endpoints and DTOs.
/// </summary>
/// <param name="UnitValueScore">
/// From 1 to 10, an abstract relative value of one unit. <see langword="null"/> when not valued.
/// </param>
/// <param name="TrackingMode">Defaults to entity-tracked.</param>
public sealed record ArticleCreateDto(
    Name Name,
    Description? Description = null,
    TimeSpan? ShelfLife = null,
    UnitValueScore? UnitValueScore = null,
    Color? Color = null,
    Mass? Mass = null,
    ArticleDimensionDto? Dimension = null,
    ExternalId? ExternalId = null,
    IReadOnlyCollection<Guid>? PartitionsToAdd = null,
    ArticleTrackingMode? TrackingMode = null
) : IArticleCommonCreate;

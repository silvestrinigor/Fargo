using Fargo.Core.Informations;
using System.Drawing;
using UnitsNet;

namespace Fargo.Application.Dtos.Articles;

/// <summary>
/// Creates a kit: a predefined set of components, each with a quantity. The kit is tracked like its components, which
/// must all share one tracking mode.
/// </summary>
/// <param name="KitComponents">The components and how many of each the kit holds. At least one is required.</param>
public sealed record ArticleCreateKitDto(
    Name Name,
    IReadOnlyCollection<ArticleKitComponentDto> KitComponents,
    Description? Description = null,
    TimeSpan? ShelfLife = null,
    UnitValueScore? UnitValueScore = null,
    Color? Color = null,
    Mass? Mass = null,
    ArticleDimensionDto? Dimension = null,
    ExternalId? ExternalId = null,
    IReadOnlyCollection<Guid>? PartitionsToAdd = null
) : IArticleCommonCreate;

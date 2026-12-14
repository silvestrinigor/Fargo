using Fargo.Core.Informations;
using System.Drawing;
using UnitsNet;

namespace Fargo.Application.Dtos.Articles;

/// <summary>
/// Creates a variation of another article. The variation is tracked like its source.
/// </summary>
/// <param name="FromArticleGuid">The article this is a variation of.</param>
public sealed record ArticleCreateVariationDto(
    Name Name,
    Guid FromArticleGuid,
    Description? Description = null,
    TimeSpan? ShelfLife = null,
    UnitValueScore? UnitValueScore = null,
    Color? Color = null,
    Mass? Mass = null,
    ArticleDimensionDto? Dimension = null,
    ExternalId? ExternalId = null,
    IReadOnlyCollection<Guid>? PartitionsToAdd = null
) : IArticleCommonCreate;

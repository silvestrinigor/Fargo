using Fargo.Core.Informations;
using System.Drawing;
using UnitsNet;

namespace Fargo.Application.Dtos.Articles;

/// <summary>
/// Creates a pack: a number of units of one other article. The pack is tracked like its source.
/// </summary>
/// <param name="FromArticleGuid">The article the pack is made of.</param>
/// <param name="Quantity">How many units of the source article one pack holds.</param>
public sealed record ArticleCreatePackDto(
    Name Name,
    Guid FromArticleGuid,
    Scalar Quantity,
    Description? Description = null,
    TimeSpan? ShelfLife = null,
    UnitValueScore? UnitValueScore = null,
    Color? Color = null,
    Mass? Mass = null,
    ArticleDimensionDto? Dimension = null,
    ExternalId? ExternalId = null,
    IReadOnlyCollection<Guid>? PartitionsToAdd = null
) : IArticleCommonCreate;

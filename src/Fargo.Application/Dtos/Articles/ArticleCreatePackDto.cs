using Fargo.Core.Entities.Articles;
using Fargo.Core.Informations;
using System.Drawing;
using UnitsNet;

namespace Fargo.Application.Dtos.Articles;

/// <summary>
/// Creates a pack: a number of units of one other article.
/// </summary>
/// <param name="FromArticleGuid">The article the pack is made of.</param>
/// <param name="Quantity">How many units of the source article one pack holds.</param>
/// <param name="TrackingMode">
/// The tracking mode of the pack. Leave <see langword="null"/> to track it like its source. The only other value
/// allowed is an entity-tracked pack of an event-tracked source, which converts bulk event stock into a countable
/// pack item.
/// </param>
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
    IReadOnlyCollection<Guid>? PartitionsToAdd = null,
    ArticleTrackingMode? TrackingMode = null
) : IArticleCommonCreate;

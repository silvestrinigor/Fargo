using Fargo.Core.Informations;
using System.Drawing;
using UnitsNet;

namespace Fargo.Application.Dtos.Articles;

/// <summary>
/// Creates a container article. Containers are always entity-tracked.
/// </summary>
/// <param name="MaxMass">The mass the contents at any depth may reach. <see langword="null"/> means no limit.</param>
/// <param name="MaxVolume">
/// The volume the direct contents may take, as the sum of their volumes. <see langword="null"/> means no limit.
/// </param>
/// <param name="AllowedArticles">
/// Empty or <see langword="null"/> means the container has no allow-list constraint.
/// </param>
public sealed record ArticleCreateContainerDto(
    Name Name,
    Mass? MaxMass = null,
    Volume? MaxVolume = null,
    IReadOnlyCollection<ArticleContainerAllowedArticleDto>? AllowedArticles = null,
    Description? Description = null,
    TimeSpan? ShelfLife = null,
    UnitValueScore? UnitValueScore = null,
    Color? Color = null,
    Mass? Mass = null,
    ArticleDimensionDto? Dimension = null,
    ExternalId? ExternalId = null,
    IReadOnlyCollection<Guid>? PartitionsToAdd = null
) : IArticleCommonCreate;

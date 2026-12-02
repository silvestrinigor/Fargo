using UnitsNet;

namespace Fargo.Application.Dtos.Articles;

/// <param name="MaxArea">
/// The floor space the direct contents may take, as the sum of their footprints (the first two dimensions of each
/// article multiplied). <see langword="null"/> means no limit.
/// </param>
/// <param name="AllowedArticles">
/// Empty or <see langword="null"/> means the container has no allow-list constraint.
/// </param>
public sealed record ArticleContainerDto(
    Mass? MaxMass = null,
    IReadOnlyCollection<ArticleContainerAllowedArticleDto>? AllowedArticles = null,
    Area? MaxArea = null
);
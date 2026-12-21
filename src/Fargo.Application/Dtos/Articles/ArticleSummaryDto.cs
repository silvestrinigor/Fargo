using Fargo.Core.Entities.Articles;
using Fargo.Core.Informations;
using System.Drawing;
using System.Linq.Expressions;

namespace Fargo.Application.Dtos.Articles;

/// <summary>
/// What an article list returns: the columns of the article itself, without the dimension, mass, shelf life, partitions
/// and the variation, pack, kit and container parts. <see cref="ArticleDto"/>, from the get-by-guid and
/// get-by-external-id queries, has the rest.
/// </summary>
/// <param name="UnitValueScore">From 1 to 10, an abstract relative value of one unit. <see langword="null"/> when not valued.</param>
public sealed record ArticleSummaryDto(
    Guid Guid,
    Name Name,
    Description Description,
    ExternalId? ExternalId,
    ArticleType ArticleType,
    ArticleTrackingMode TrackingMode,
    bool IsActive,
    Color? Color,
    UnitValueScore? UnitValueScore
);

public static class ArticleSummaryDtoMapping
{
    /// <summary>
    /// Expression tree, so the query provider can translate it to SQL. It reads only the article's own columns, so the
    /// query has no joins.
    /// </summary>
    public static readonly Expression<Func<Article, ArticleSummaryDto>> Projection = article
        => new ArticleSummaryDto(
            article.Guid,
            article.Name!.Value,
            article.Description,
            article.ExternalId,
            article.ArticleType,
            article.TrackingMode,
            article.IsActive,
            article.Color,
            article.UnitValueScore);
}

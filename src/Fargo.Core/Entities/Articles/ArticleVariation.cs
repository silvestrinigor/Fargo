using Fargo.Core.Common;

namespace Fargo.Core.Entities.Articles;

/// <summary>
/// Links a variation article to the article it was derived from.
/// </summary>
public sealed class ArticleVariation
{
    public Guid VariationArticleGuid { get; private init; }

    public Article VariationArticle { get; private init; } = null!;

    public Guid FromArticleGuid { get; private init; }

    public Article FromArticle { get; private init; } = null!;

    // Required by EF Core.
    private ArticleVariation()
    {
    }

    internal ArticleVariation(Article fromArticle, Article variationArticle)
    {
        ArgumentNullException.ThrowIfNull(fromArticle);

        ArgumentNullException.ThrowIfNull(variationArticle);

        fromArticle.ThrowIfInactive("as the source of a variation");

        // A variation is its own article type and has no container part, so a variation of a container could not
        // hold anything. A container variant is modelled as another container article.
        if (fromArticle.ArticleType == ArticleType.Container)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ArticleVariationOfContainerNotAllowed,
                $"Article '{fromArticle.Guid}' is a container, so it cannot have variations.",
                FargoErrorType.InvalidOperation);
        }

        FromArticle = fromArticle;
        FromArticleGuid = fromArticle.Guid;

        VariationArticle = variationArticle;
        VariationArticleGuid = variationArticle.Guid;
    }
}

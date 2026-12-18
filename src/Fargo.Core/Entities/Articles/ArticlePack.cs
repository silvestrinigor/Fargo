using Fargo.Core.Common;
using UnitsNet;
using UnitsNet.NumberExtensions.NumberToScalar;

namespace Fargo.Core.Entities.Articles;

/// <summary>
/// Defines a pack article as a quantity of another article sold or stored as one article,
/// for example twelve units of the source article.
/// </summary>
public sealed class ArticlePack
{
    public Guid PackArticleGuid { get; private init; }

    public Article PackArticle { get; private init; } = null!;

    public Guid FromArticleGuid { get; private init; }

    public Article FromArticle { get; private init; } = null!;

    public Scalar Quantity { get; private init; }

    // Required by EF Core.
    private ArticlePack()
    {
    }

    internal ArticlePack(Article packArticle, Article fromArticle, Scalar quantity)
    {
        ArgumentNullException.ThrowIfNull(packArticle);

        ArgumentNullException.ThrowIfNull(fromArticle);

        fromArticle.ThrowIfInactive("as the source of a pack");

        if (packArticle.Guid == fromArticle.Guid)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ArticlePackReferencesItself,
                "A pack cannot reference itself.",
                FargoErrorType.InvalidOperation);
        }

        PackArticle = packArticle;
        PackArticleGuid = packArticle.Guid;

        FromArticle = fromArticle;
        FromArticleGuid = fromArticle.Guid;

        ValidateQuantity(quantity);
        ThrowIfNotWholeForEntity(fromArticle, quantity);
        Quantity = quantity;
    }

    /// <summary>
    /// An entity-tracked source is counted as individual items, so a pack or kit can only hold whole units of it.
    /// </summary>
    /// <remarks>
    /// Checked when the article is created, so the mistake does not surface later as an assembly that can never succeed.
    /// </remarks>
    /// <exception cref="FargoCoreException">The source is entity-tracked and the quantity is fractional.</exception>
    internal static void ThrowIfNotWholeForEntity(Article fromArticle, Scalar quantity)
    {
        if (fromArticle.TrackingMode == ArticleTrackingMode.Entity && quantity.Amount % 1 != 0)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ArticleComponentQuantityNotWhole,
                $"Article '{fromArticle.Guid}' is entity-tracked, so {quantity.Amount} units is not allowed; use a whole number.",
                FargoErrorType.InvalidOperation);
        }
    }

    internal static void ValidateQuantity(Scalar quantity)
    {
        if (quantity <= 0.Amount())
        {
            throw new ArgumentOutOfRangeException(
                nameof(quantity),
                quantity,
                "The pack quantity must be greater than zero.");
        }
    }
}

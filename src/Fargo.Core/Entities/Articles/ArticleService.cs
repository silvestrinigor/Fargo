using Fargo.Core.Common;
using Fargo.Core.Exceptions.Articles;
using Fargo.Core.Informations;

namespace Fargo.Core.Entities.Articles;

/// <summary>
/// Article rules that need repository access and so cannot be enforced by <see cref="Article"/>.
/// </summary>
public sealed class ArticleService(IArticleRepository articleRepository)
{
    /// <remarks>
    /// An event-tracked article never has items, so the item check is skipped for it. Its stock events are deleted
    /// with it, as are the events of an entity-tracked article that no longer has items.
    /// </remarks>
    /// <exception cref="FargoCoreException">
    /// The article has associated items or is a dependency of another article.
    /// </exception>
    public async Task ValidateArticleCanBeDeletedAsync(Article article, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(article);

        var hasItems = article.TrackingMode == ArticleTrackingMode.Entity
            && await articleRepository.HasItemsAssociatedAsync(article.Guid, cancellationToken);

        if (hasItems)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ArticleHasItems,
                $"Article '{article.Guid}' cannot be deleted because it has associated items.",
                FargoErrorType.InvalidOperation);
        }

        var isArticleDependence = await articleRepository.IsDependencyOfAnotherArticleAsync(article.Guid, cancellationToken);

        if (isArticleDependence)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ArticleIsDependency,
                $"Article '{article.Guid}' cannot be deleted because it is a dependency of another article.",
                FargoErrorType.InvalidOperation);
        }
    }

    /// <exception cref="FargoCoreException">
    /// The external id is already assigned to another article.
    /// </exception>
    public async Task ValidateExternalIdIsAvailableAsync(ExternalId externalId, CancellationToken cancellationToken = default)
    {
        var exists = await articleRepository.ExistsByExternalIdAsync(externalId, cancellationToken);

        if (exists)
        {
            throw new ArticleExternalIdInUseFargoCoreException(externalId);
        }
    }
}

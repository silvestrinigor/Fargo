using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Articles;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;

namespace Fargo.Application.Commands.Articles;

/// <summary>
/// What every article-creation handler shares once the typed <see cref="Article"/> is built: the common fields, the
/// external id, the partitions, and adding the article with its created event.
/// </summary>
internal static class ArticleCreateHelper
{
    public static async Task ApplyCommonAndPersistAsync(
        Article article,
        IArticleCommonCreate dto,
        ArticleService articleService,
        IArticleRepository articleRepository,
        IPartitionRepository partitionRepository,
        IActorRepository actorRepository,
        IArticleEventRepository articleEventRepository,
        ResolvedActor actor,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        article.Description = dto.Description ?? Description.Empty;

        article.ShelfLife = dto.ShelfLife;

        article.SetUnitValueScore(dto.UnitValueScore);

        article.Color = dto.Color;

        article.SetMetrics(dto.Mass, dto.Dimension?.LengthX, dto.Dimension?.LengthY, dto.Dimension?.LengthZ);

        if (dto.ExternalId is { } externalId)
        {
            await articleService.ValidateExternalIdIsAvailableAsync(externalId, cancellationToken);

            article.ExternalId = externalId;
        }

        if (dto.PartitionsToAdd is { Count: > 0 } partitionsToAdd)
        {
            foreach (var partitionGuid in partitionsToAdd.Distinct())
            {
                var partition = await partitionRepository.GetByGuidAsync(partitionGuid, cancellationToken);

                EntityNotFoundFargoApplicationException.ThrowIfNull(partition, partitionGuid);

                actor.ThrowIfAccessDenied(partition);

                article.AddPartition(partition);
            }
        }
        else
        {
            foreach (var partition in await actor.ResolveDefaultPartitionsAsync(actorRepository, partitionRepository, cancellationToken))
            {
                article.AddPartition(partition);
            }
        }

        articleRepository.Add(article);

        articleEventRepository.Add(ArticleEvent.NewCreatedEvent(article, timeProvider.GetUtcNow(), actor.Guid));
    }

    /// <summary>
    /// A variation, pack or kit is tracked like its source. These DTOs no longer carry a tracking mode, so there is
    /// nothing to reconcile; the helper exists for the source lookup the handlers share.
    /// </summary>
    public static async Task<Article> ResolveSourceAsync(
        Guid fromArticleGuid,
        IArticleRepository articleRepository,
        ResolvedActor actor,
        CancellationToken cancellationToken)
    {
        var fromArticle = await articleRepository.GetByGuidAsync(fromArticleGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(fromArticle, fromArticleGuid);

        actor.ThrowIfAccessDenied(fromArticle);

        return fromArticle;
    }
}

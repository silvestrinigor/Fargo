using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Articles;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using UnitsNet;

namespace Fargo.Application.Commands.Articles;

public sealed record ArticleCreateCommand(
    ArticleCreateDto Create
) : ICommand<Guid>;

public sealed class ArticleCreateCommandHandler(
    ArticleService articleService, IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IPartitionRepository partitionRepository,
    ICurrentActor currentActor,
    IArticleEventRepository articleEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<ArticleCreateCommand, Guid>
{
    public async Task<Guid> HandleAsync(ArticleCreateCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.CreateArticle);

        Article article;

        switch (command.Create.ArticleType)
        {
            case ArticleType.Default:
                {
                    article = Article.NewArticle(command.Create.Name, command.Create.TrackingMode ?? ArticleTrackingMode.Entity);

                    break;
                }

            case ArticleType.Variation:
                {
                    if (command.Create.Variation?.FromArticleGuid is null)
                    {
                        throw new FargoApplicationException(
                            "Variation from article guid must be informed when the article type is variation.", FargoErrorType.InvalidOperation);
                    }

                    var fromArticle = await articleRepository.GetByGuidAsync(command.Create.Variation.FromArticleGuid, cancellationToken);

                    EntityNotFoundFargoApplicationException.ThrowIfNull(fromArticle, command.Create.Variation.FromArticleGuid);

                    actor.ThrowIfAccessDenied(fromArticle);

                    ThrowIfTrackingModeMismatch(command.Create.TrackingMode, fromArticle.TrackingMode, "variation");

                    article = Article.NewArticleVariation(command.Create.Name, fromArticle);

                    break;
                }

            case ArticleType.Pack:
                {
                    if (command.Create.Pack?.FromArticleGuid is null)
                    {
                        throw new FargoApplicationException(
                            "Pack from article guid must be informed when the article type is pack.", FargoErrorType.InvalidOperation);
                    }

                    if (command.Create.Pack?.Quantity is null)
                    {
                        throw new FargoApplicationException(
                            "Pack quantity should be informed when article type is pack.", FargoErrorType.InvalidOperation);
                    }

                    var fromArticle = await articleRepository.GetByGuidAsync(command.Create.Pack!.FromArticleGuid, cancellationToken);

                    EntityNotFoundFargoApplicationException.ThrowIfNull(fromArticle, command.Create.Pack.FromArticleGuid);

                    actor.ThrowIfAccessDenied(fromArticle);

                    ThrowIfTrackingModeMismatch(command.Create.TrackingMode, fromArticle.TrackingMode, "pack");

                    article = Article.NewArticlePack(command.Create.Name, fromArticle, command.Create.Pack.Quantity);

                    break;
                }

            case ArticleType.Kit:
                {
                    if (command.Create.KitComponents is null || command.Create.KitComponents.Count == 0)
                    {
                        throw new FargoApplicationException(
                            "Kit components should be informed when article type is kit.", FargoErrorType.InvalidOperation);
                    }

                    var kitComponents = new List<(Article, Scalar)>();

                    foreach (var kdo in command.Create.KitComponents!)
                    {
                        var fromArticle = await articleRepository.GetByGuidAsync(kdo.ArticleGuid, cancellationToken);

                        EntityNotFoundFargoApplicationException.ThrowIfNull(fromArticle, kdo.ArticleGuid);

                        actor.ThrowIfAccessDenied(fromArticle);

                        var kit = (fromArticle, kdo.Quantity);

                        kitComponents.Add(kit);
                    }

                    // A kit takes the tracking mode of its components; Core rejects components that do not all share one.
                    ThrowIfTrackingModeMismatch(command.Create.TrackingMode, kitComponents[0].Item1.TrackingMode, "kit");

                    article = Article.NewArticleKit(command.Create.Name, kitComponents);

                    break;
                }

            case ArticleType.Container:
                {
                    var allowedArticles = new List<(Article Article, Scalar? MaxQuantity)>();

                    if (command.Create.Container?.AllowedArticles is { Count: > 0 } allowedArticleDtos)
                    {
                        foreach (var allowed in allowedArticleDtos)
                        {
                            var allowedArticle = await articleRepository.GetByGuidAsync(allowed.ArticleGuid, cancellationToken);

                            EntityNotFoundFargoApplicationException.ThrowIfNull(allowedArticle, allowed.ArticleGuid);

                            actor.ThrowIfAccessDenied(allowedArticle);

                            allowedArticles.Add((allowedArticle, allowed.MaxQuantity));
                        }
                    }

                    article = Article.NewArticleContainer(
                        command.Create.Name,
                        command.Create.Container?.MaxMass,
                        allowedArticles,
                        command.Create.Container?.MaxVolume);

                    break;
                }

            default:
                throw new FargoApplicationException("Article type not supported.", FargoErrorType.InvalidOperation);
        }

        article.Description = command.Create.Description ?? Description.Empty;

        article.ShelfLife = command.Create.ShelfLife;

        article.SetUnitValueScore(command.Create.UnitValueScore);

        article.Color = command.Create.Color ?? null;

        article.SetMetrics(
            command.Create.Mass ?? null,

            command.Create.Dimension?.LengthX ?? null,

            command.Create.Dimension?.LengthY ?? null,

            command.Create.Dimension?.LengthZ ?? null
        );

        if (command.Create.ExternalId is { } externalId)
        {
            await articleService.ValidateExternalIdIsAvailableAsync(externalId, cancellationToken);

            article.ExternalId = externalId;
        }

        if (command.Create.PartitionsToAdd is { Count: > 0 } partitionsToAdd)
        {
            foreach (var partitionGuid in partitionsToAdd.Distinct())
            {
                var partition = await partitionRepository.GetByGuidAsync(partitionGuid, cancellationToken);

                EntityNotFoundFargoApplicationException.ThrowIfNull(partition, partitionGuid);

                actor.ThrowIfAccessDenied(partition);

                article.AddPartition(partition);
            }
        }

        articleRepository.Add(article);

        articleEventRepository.Add(ArticleEvent.NewCreatedEvent(article, timeProvider.GetUtcNow(), actor.Guid));

        return article.Guid;
    }

    // A variation, pack or kit is tracked like its source, so the client may omit trackingMode. When it is given and
    // differs from the source, the request is rejected rather than silently overridden.
    private static void ThrowIfTrackingModeMismatch(ArticleTrackingMode? requested, ArticleTrackingMode source, string articleType)
    {
        if (requested is { } mode && mode != source)
        {
            throw new FargoApplicationException(
                $"A {articleType} article is tracked like its source ({source}), but trackingMode was {mode}. "
                + "Omit trackingMode or set it to the source's tracking mode.",
                FargoErrorType.InvalidOperation);
        }
    }
}

using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Articles;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Articles;

public sealed record ArticleUpdateCommand(
    Guid ArticleGuid,
    ArticleUpdateDto Article
) : ICommand;

public sealed class ArticleUpdateCommandHandler(
    IActorRepository actorRepository, ArticleService articleService,
    IArticleRepository articleRepository,
    ICurrentActor currentActor,
    IArticleEventRepository articleEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<ArticleUpdateCommand>
{
    public async Task HandleAsync(ArticleUpdateCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.EditArticle);

        var article = await articleRepository.GetByGuidAsync(command.ArticleGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(article, command.ArticleGuid);

        actor.ThrowIfWriteAccessDenied(article);

        var articleUpdateDto = command.Article;

        // Only the names of the fields that were asked to change are recorded, never their values.
        var changedFields = new List<string>();

        if (articleUpdateDto.Name is { } name)
        {
            article.Name = name;
            changedFields.Add("name");
        }

        if (articleUpdateDto.Description is { } description)
        {
            article.Description = description;
            changedFields.Add("description");
        }

        if (articleUpdateDto.RemoveShelfLife is true)
        {
            article.ShelfLife = null;
            changedFields.Add("shelfLife");
        }
        else if (articleUpdateDto.ShelfLife is { } shelfLife)
        {
            article.ShelfLife = shelfLife;
            changedFields.Add("shelfLife");
        }

        if (articleUpdateDto.RemoveUnitValueScore is true)
        {
            article.SetUnitValueScore(null);

            changedFields.Add("unitValueScore");
        }
        else if (articleUpdateDto.UnitValueScore is { } unitValueScore)
        {
            article.SetUnitValueScore(unitValueScore);

            changedFields.Add("unitValueScore");
        }

        if (
            articleUpdateDto.RemoveMass is true ||
            articleUpdateDto.Mass is not null ||
            articleUpdateDto.Dimension?.RemoveLengthX is true ||
            articleUpdateDto.Dimension?.LengthX is not null ||
            articleUpdateDto.Dimension?.RemoveLengthY is true ||
            articleUpdateDto.Dimension?.LengthY is not null ||
            articleUpdateDto.Dimension?.RemoveLengthZ is true ||
            articleUpdateDto.Dimension?.LengthZ is not null)
        {
            article.SetMetrics(
                articleUpdateDto.RemoveMass is true
                    ? null : articleUpdateDto.Mass ?? article.Mass,

                articleUpdateDto.Dimension?.RemoveLengthX is true
                    ? null : articleUpdateDto.Dimension?.LengthX ?? article.Dimension.X,

                articleUpdateDto.Dimension?.RemoveLengthY is true
                    ? null : articleUpdateDto.Dimension?.LengthY ?? article.Dimension.Y,

                articleUpdateDto.Dimension?.RemoveLengthZ is true
                    ? null : articleUpdateDto.Dimension?.LengthZ ?? article.Dimension.Z);
        }

        if (articleUpdateDto.RemoveMass is true || articleUpdateDto.Mass is not null)
        {
            changedFields.Add("mass");
        }

        if (articleUpdateDto.Dimension?.RemoveLengthX is true || articleUpdateDto.Dimension?.LengthX is not null)
        {
            changedFields.Add("lengthX");
        }

        if (articleUpdateDto.Dimension?.RemoveLengthY is true || articleUpdateDto.Dimension?.LengthY is not null)
        {
            changedFields.Add("lengthY");
        }

        if (articleUpdateDto.Dimension?.RemoveLengthZ is true || articleUpdateDto.Dimension?.LengthZ is not null)
        {
            changedFields.Add("lengthZ");
        }

        if (articleUpdateDto.RemoveColor)
        {
            article.Color = null;
            changedFields.Add("color");
        }
        else if (articleUpdateDto.Color is { } color)
        {
            article.Color = color;
            changedFields.Add("color");
        }

        if (articleUpdateDto.RemoveExternalId)
        {
            article.ExternalId = null;
            changedFields.Add("externalId");
        }
        else if (articleUpdateDto.ExternalId is { } externalId && externalId != article.ExternalId)
        {
            await articleService.ValidateExternalIdIsAvailableAsync(externalId, cancellationToken);

            article.ExternalId = externalId;
            changedFields.Add("externalId");
        }

        if (changedFields.Count > 0)
        {
            articleEventRepository.Add(
                ArticleEvent.NewEditedEvent(article, changedFields, timeProvider.GetUtcNow(), actor.Guid));
        }
    }
}

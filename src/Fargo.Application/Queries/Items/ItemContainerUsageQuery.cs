using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;

namespace Fargo.Application.Queries.Items;

/// <summary>
/// The mass used inside a container, with its nested containers, against its maximum mass. The result is
/// <see langword="null"/> when the item does not exist or is not visible to the caller.
/// </summary>
public sealed record ItemContainerUsageQuery(Guid ItemGuid) : IQuery<ItemContainerUsageDto?>;

public sealed class ItemContainerUsageQueryHandler(
    IActorRepository actorRepository,
    IItemQueryRepository itemQueryRepository,
    IArticleQueryRepository articleQueryRepository,
    IItemRepository itemRepository,
    ICurrentActor currentActor
) : IQueryHandler<ItemContainerUsageQuery, ItemContainerUsageDto?>
{
    public async Task<ItemContainerUsageDto?> HandleAsync(
        ItemContainerUsageQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadItem);

        var item = await itemQueryRepository.GetInfoByGuidAsync(query.ItemGuid, actor.PartitionAccessGuids, cancellationToken);

        if (item is null)
        {
            return null;
        }

        var article = await articleQueryRepository.GetInfoByGuidAsync(item.ArticleGuid, cancellationToken: cancellationToken);

        if (article is not { ArticleType: ArticleType.Container })
        {
            throw new FargoApplicationException(
                FargoErrorCodes.ItemNotAContainer,
                $"Item '{query.ItemGuid}' is not a container, so it has no usage.",
                FargoErrorType.InvalidOperation);
        }

        var contents = await itemRepository.GetContainerContentsAsync(query.ItemGuid, cancellationToken);

        // The container was deleted between the two reads.
        if (contents is null)
        {
            return null;
        }

        var massUsage = new ContainerMassUsage(contents.Mass.Total, article.Container?.MaxMass);
        var volumeUsage = new ContainerVolumeUsage(contents.DirectVolume.Total, article.Container?.MaxVolume);

        return new ItemContainerUsageDto(
            query.ItemGuid,
            ItemContainerMassUsageDto.From(massUsage, contents.LostMass),
            ItemContainerVolumeUsageDto.From(volumeUsage, contents.LostVolume),
            contents.Mass.UnknownMassCount > 0,
            contents.DirectVolume.UnknownVolumeCount > 0,
            contents.CalculatedAt);
    }
}

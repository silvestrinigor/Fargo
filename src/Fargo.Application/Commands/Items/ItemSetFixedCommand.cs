using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Items;

/// <summary>
/// Fixes an item in place or releases it. A fixed item keeps its container and position but can no longer be moved
/// into another container or removed from its container. Releasing it only lets it move again; it stays where it is.
/// </summary>
/// <remarks>
/// Idempotent: asking for the state the item already has does nothing and records no event.
/// </remarks>
public sealed record ItemSetFixedCommand(
    Guid ItemGuid,
    bool IsFixed
) : ICommand;

public sealed class ItemSetFixedCommandHandler(
    IActorRepository actorRepository,
    IItemRepository itemRepository,
    IItemEventRepository itemEventRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ItemSetFixedCommand>
{
    public async Task HandleAsync(ItemSetFixedCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.FixItem);

        var item = await itemRepository.GetByGuidAsync(command.ItemGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(item, command.ItemGuid);

        actor.ThrowIfWriteAccessDenied(item);

        if (item.IsFixed == command.IsFixed)
        {
            return;
        }

        var at = timeProvider.GetUtcNow();

        if (command.IsFixed)
        {
            item.Fix();

            itemEventRepository.Add(ItemEvent.NewFixedEvent(item, at, actor.Guid));

            return;
        }

        item.Unfix();

        itemEventRepository.Add(ItemEvent.NewUnfixedEvent(item, at, actor.Guid));
    }
}

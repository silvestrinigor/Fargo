using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Items;

namespace Fargo.Application.Commands.Items;

/// <summary>
/// Changes an item's own name and note. These are item metadata, not stock or location, so the change records no
/// item event.
/// </summary>
public sealed record ItemUpdateCommand(
    Guid ItemGuid,
    ItemUpdateDto Update
) : ICommand;

public sealed class ItemUpdateCommandHandler(
    IActorRepository actorRepository,
    IItemRepository itemRepository,
    ICurrentActor currentActor
) : ICommandHandler<ItemUpdateCommand>
{
    public async Task HandleAsync(ItemUpdateCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.EditItem);

        var item = await itemRepository.GetByGuidAsync(command.ItemGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(item, command.ItemGuid);

        actor.ThrowIfWriteAccessDenied(item);

        if (command.Update.Name is { } name)
        {
            item.SetName(name);
        }

        if (command.Update.Description is { } description)
        {
            item.SetDescription(description);
        }
    }
}

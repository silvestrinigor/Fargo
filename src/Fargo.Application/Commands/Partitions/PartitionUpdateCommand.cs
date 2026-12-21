using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Partitions;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Partitions;

public sealed record PartitionUpdateCommand(
    Guid PartitionGuid,
    PartitionUpdateDto Update
) : ICommand;

public sealed class PartitionUpdateCommandHandler(
    IActorRepository actorRepository,
    IPartitionRepository partitionRepository,
    ICurrentActor currentActor,
    IPartitionEventRepository partitionEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<PartitionUpdateCommand>
{
    public async Task HandleAsync(PartitionUpdateCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.EditPartition);

        var partitionToEdit = await partitionRepository.GetByGuidAsync(command.PartitionGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(partitionToEdit, command.PartitionGuid);

        actor.ThrowIfWriteAccessDenied(partitionToEdit);

        // Only the names of the fields that were asked to change are recorded, never their values.
        var changedFields = new List<string>();

        if (command.Update.Name is { } name)
        {
            partitionToEdit.Name = name;
            changedFields.Add("name");
        }

        if (command.Update.Description is { } description)
        {
            partitionToEdit.Description = description;
            changedFields.Add("description");
        }

        if (changedFields.Count > 0)
        {
            partitionEventRepository.Add(PartitionEvent.NewEditedEvent(partitionToEdit, changedFields, timeProvider.GetUtcNow(), actor.Guid));
        }
    }
}

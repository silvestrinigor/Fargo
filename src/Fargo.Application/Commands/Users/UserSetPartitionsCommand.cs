using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Users;

public sealed record UserSetPartitionsCommand(Guid UserGuid, PartitionsChangeDto Change) : ICommand;

public sealed class UserSetPartitionsCommandHandler(
    IActorRepository actorRepository,
    IUserRepository userRepository,
    IPartitionRepository partitionRepository,
    ICurrentActor currentActor,
    IUserEventRepository userEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<UserSetPartitionsCommand>
{
    public async Task HandleAsync(
        UserSetPartitionsCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ChangeUserPartitions);

        var plan = PartitionsChangePlan.From(command.Change);

        var user = await userRepository.GetByGuidAsync(command.UserGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(user, command.UserGuid, EntityType.Actor);

        actor.ThrowIfWriteAccessDenied(user.Actor);

        await plan.ApplyAsync(
            actor,
            partitionRepository,
            user.Actor.AddPartition,
            user.Actor.RemovePartition,
            (partition, accessType, isDenied) => user.Actor.AddPartitionAccess(partition, accessType, isDenied),
            user.Actor.RemovePartitionAccess,
            cancellationToken);

        userEventRepository.Add(UserEvent.NewPartitionsChangedEvent(user.Actor, timeProvider.GetUtcNow(), actor.Guid));
    }
}

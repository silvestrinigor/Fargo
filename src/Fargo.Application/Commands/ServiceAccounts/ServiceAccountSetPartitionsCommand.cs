using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.ServiceAccounts;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.ServiceAccounts;

public sealed record ServiceAccountSetPartitionsCommand(Guid ServiceAccountGuid, PartitionsChangeDto Change) : ICommand;

public sealed class ServiceAccountSetPartitionsCommandHandler(
    IActorRepository actorRepository,
    IServiceAccountRepository serviceAccountRepository,
    IPartitionRepository partitionRepository,
    ICurrentActor currentActor,
    IServiceAccountEventRepository serviceAccountEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<ServiceAccountSetPartitionsCommand>
{
    public async Task HandleAsync(
        ServiceAccountSetPartitionsCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ChangeServiceAccountPartitions);

        var plan = PartitionsChangePlan.From(command.Change);

        var account = await serviceAccountRepository.GetByGuidAsync(command.ServiceAccountGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(account, command.ServiceAccountGuid, EntityType.Actor);

        actor.ThrowIfWriteAccessDenied(account.Actor);

        await plan.ApplyAsync(
            actor,
            partitionRepository,
            account.Actor.AddPartition,
            account.Actor.RemovePartition,
            (partition, accessType, isDenied) => account.Actor.AddPartitionAccess(partition, accessType, isDenied),
            account.Actor.RemovePartitionAccess,
            cancellationToken);

        serviceAccountEventRepository.Add(ServiceAccountEvent.NewPartitionsChangedEvent(account.Actor, timeProvider.GetUtcNow(), actor.Guid));
    }
}

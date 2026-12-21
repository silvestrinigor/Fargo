using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.ServiceAccounts;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.ServiceAccounts;

public sealed record ServiceAccountSetPermissionsCommand(Guid ServiceAccountGuid, PermissionsChangeDto Change) : ICommand;

public sealed class ServiceAccountSetPermissionsCommandHandler(
    IActorRepository actorRepository,
    IServiceAccountRepository serviceAccountRepository,
    ICurrentActor currentActor,
    IServiceAccountEventRepository serviceAccountEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<ServiceAccountSetPermissionsCommand>
{
    public async Task HandleAsync(
        ServiceAccountSetPermissionsCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ChangeServiceAccountPermissions);

        var (toAdd, toRemove) = ActorPermissionChangeExtensions.ValidatePermissionsChange(command.Change);

        var account = await serviceAccountRepository.GetByGuidAsync(command.ServiceAccountGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(account, command.ServiceAccountGuid, EntityType.Actor);

        actor.ThrowIfWriteAccessDenied(account.Actor);

        actor.ThrowIfChangingOwnPermissions(account.ActorGuid, ActorType.Service);

        actor.ApplyPermissionsChange(toAdd, toRemove, (action => account.Actor.AddPermission(action)), account.Actor.RemovePermission);

        serviceAccountEventRepository.Add(ServiceAccountEvent.NewPermissionsChangedEvent(account.Actor, timeProvider.GetUtcNow(), actor.Guid));
    }
}

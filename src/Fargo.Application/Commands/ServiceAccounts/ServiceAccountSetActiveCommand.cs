using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.ServiceAccounts;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.ServiceAccounts;

public sealed record ServiceAccountSetActiveCommand(Guid ServiceAccountGuid, bool IsActive) : ICommand;

public sealed class ServiceAccountSetActiveCommandHandler(
    IActorRepository actorRepository,
    IServiceAccountRepository serviceAccountRepository,
    ICurrentActor currentActor,
    IServiceAccountEventRepository serviceAccountEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<ServiceAccountSetActiveCommand>
{
    public async Task HandleAsync(
        ServiceAccountSetActiveCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ActivateServiceAccount);

        var account = await serviceAccountRepository.GetByGuidAsync(command.ServiceAccountGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(account, command.ServiceAccountGuid, EntityType.Actor);

        actor.ThrowIfWriteAccessDenied(account.Actor);

        // Setting the state the account already has changes nothing, so it records nothing.
        if (account.Actor.IsActive == command.IsActive)
        {
            return;
        }

        if (command.IsActive)
        {
            account.Actor.Activate();

            serviceAccountEventRepository.Add(ServiceAccountEvent.NewActivatedEvent(account.Actor, timeProvider.GetUtcNow(), actor.Guid));
        }
        else
        {
            account.Actor.Deactivate();

            // Invalidates the tokens already issued to the account.
            account.RotateAuthVersion();

            serviceAccountEventRepository.Add(ServiceAccountEvent.NewDeactivatedEvent(account.Actor, timeProvider.GetUtcNow(), actor.Guid));
        }
    }
}

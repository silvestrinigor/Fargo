using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Users;

public sealed record UserSetActiveCommand(Guid UserGuid, bool IsActive) : ICommand;

public sealed class UserSetActiveCommandHandler(
    IActorRepository actorRepository,
    IUserRepository userRepository,
    ICurrentActor currentActor,
    IUserEventRepository userEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<UserSetActiveCommand>
{
    public async Task HandleAsync(
        UserSetActiveCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ActivateUser);

        var user = await userRepository.GetByGuidAsync(command.UserGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(user, command.UserGuid, EntityType.Actor);

        actor.ThrowIfWriteAccessDenied(user.Actor);

        // Setting the state the user already has changes nothing, so it records nothing.
        if (user.Actor.IsActive == command.IsActive)
        {
            return;
        }

        if (command.IsActive)
        {
            user.Actor.Activate();

            userEventRepository.Add(UserEvent.NewActivatedEvent(user.Actor, timeProvider.GetUtcNow(), actor.Guid));
        }
        else
        {
            user.Actor.Deactivate();

            userEventRepository.Add(UserEvent.NewDeactivatedEvent(user.Actor, timeProvider.GetUtcNow(), actor.Guid));
        }
    }
}

using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Users;

public sealed record UserSetPermissionsCommand(Guid UserGuid, PermissionsChangeDto Change) : ICommand;

public sealed class UserSetPermissionsCommandHandler(
    IActorRepository actorRepository,
    IUserRepository userRepository,
    ICurrentActor currentActor,
    IUserEventRepository userEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<UserSetPermissionsCommand>
{
    public async Task HandleAsync(
        UserSetPermissionsCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ChangeUserPermissions);

        var (toAdd, toRemove) = ActorPermissionChangeExtensions.ValidatePermissionsChange(command.Change);

        var user = await userRepository.GetByGuidAsync(command.UserGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(user, command.UserGuid, EntityType.Actor);

        actor.ThrowIfWriteAccessDenied(user.Actor);

        actor.ThrowIfChangingOwnPermissions(user.ActorGuid, ActorType.User);

        actor.ApplyPermissionsChange(toAdd, toRemove, (action => user.Actor.AddPermission(action)), user.Actor.RemovePermission);

        userEventRepository.Add(UserEvent.NewPermissionsChangedEvent(user.Actor, timeProvider.GetUtcNow(), actor.Guid));
    }
}

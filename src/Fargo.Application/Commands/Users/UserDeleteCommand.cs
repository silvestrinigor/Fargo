using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;

namespace Fargo.Application.Commands.Users;

public sealed record UserDeleteCommand(Guid UserGuid) : ICommand;

public sealed class UserDeleteCommandHandler(
    IActorRepository actorRepository,
    IUserRepository userRepository,
    ICurrentActor currentActor
) : ICommandHandler<UserDeleteCommand>
{
    public async Task HandleAsync(
        UserDeleteCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.DeleteUser);

        var user = await userRepository.GetByGuidAsync(command.UserGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(user, command.UserGuid, EntityType.Actor);

        actor.ThrowIfWriteAccessDenied(user.Actor);

        if (actor.Guid == user.ActorGuid && actor.ActorType == ActorType.User)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.UserCannotDeleteSelf,
                $"The user '{user.ActorGuid}' cannot delete their own user.",
                FargoErrorType.InvalidOperation);
        }

        user.Actor.ValidateCanBeDeleted();

        userRepository.Remove(user);
    }
}

using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Users;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Users;

public sealed record UserUpdateCommand(
    Guid UserGuid, UserUpdateDto Update
) : ICommand;

public sealed class UserUpdateCommandHandler(
    UserService userService,
    IActorRepository actorRepository,
    IUserRepository userRepository,
    ICurrentActor currentActor,
    IUserEventRepository userEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<UserUpdateCommand>
{
    public async Task HandleAsync(
        UserUpdateCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.EditUser);

        var user = await userRepository.GetByGuidAsync(command.UserGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(user, command.UserGuid, EntityType.Actor);

        actor.ThrowIfWriteAccessDenied(user.Actor);

        var userActor = user.Actor;

        // Only the names of the fields that were asked to change are recorded, never their values.
        var changedFields = new List<string>();

        if (command.Update.Nameid is not null)
        {
            await userService.ValidateUserNameidIsAvailableAsync(command.Update.Nameid.Value, cancellationToken);

            userActor.Nameid = command.Update.Nameid.Value;
            changedFields.Add("nameid");
        }

        if (command.Update.FirstName is { } firstName)
        {
            user.FirstName = firstName;
            changedFields.Add("firstName");
        }

        if (command.Update.LastName is { } lastName)
        {
            user.LastName = lastName;
            changedFields.Add("lastName");
        }

        if (command.Update.Description is { } description)
        {
            userActor.Description = description;
            changedFields.Add("description");
        }

        if (changedFields.Count > 0)
        {
            userEventRepository.Add(UserEvent.NewEditedEvent(userActor, changedFields, timeProvider.GetUtcNow(), actor.Guid));
        }
    }
}

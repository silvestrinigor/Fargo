using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.UserGroups;

public sealed record UserGroupSetActiveCommand(Guid UserGroupGuid, bool IsActive) : ICommand;

public sealed class UserGroupSetActiveCommandHandler(
    IActorRepository actorRepository,
    IUserGroupRepository userGroupRepository,
    ICurrentActor currentActor,
    IUserGroupEventRepository userGroupEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<UserGroupSetActiveCommand>
{
    public async Task HandleAsync(
        UserGroupSetActiveCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ActivateUserGroup);

        var userGroup = await userGroupRepository.GetByGuidAsync(command.UserGroupGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(userGroup, command.UserGroupGuid);

        actor.ThrowIfWriteAccessDenied(userGroup);

        // Setting the state the group already has changes nothing, so it records nothing.
        if (userGroup.IsActive == command.IsActive)
        {
            return;
        }

        if (command.IsActive)
        {
            userGroup.Activate();

            userGroupEventRepository.Add(UserGroupEvent.NewActivatedEvent(userGroup, timeProvider.GetUtcNow(), actor.Guid));
        }
        else
        {
            userGroup.Deactivate();

            userGroupEventRepository.Add(UserGroupEvent.NewDeactivatedEvent(userGroup, timeProvider.GetUtcNow(), actor.Guid));
        }
    }
}

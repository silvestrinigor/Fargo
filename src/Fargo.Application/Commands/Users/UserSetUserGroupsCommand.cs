using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Users;

public sealed record UserSetUserGroupsCommand(Guid UserGuid, UserGroupsChangeDto Change) : ICommand;

/// <remarks>
/// Adding a user to a group hands them the permissions of that group and of its ancestors, so the
/// actor must hold all of them. Removals only need access to the group.
/// </remarks>
public sealed class UserSetUserGroupsCommandHandler(
    IActorRepository actorRepository,
    IUserRepository userRepository,
    IUserGroupRepository userGroupRepository,
    ICurrentActor currentActor,
    IUserEventRepository userEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<UserSetUserGroupsCommand>
{
    public async Task HandleAsync(
        UserSetUserGroupsCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ChangeUserGroupMembers);

        var (toAdd, toRemove) = ActorScopeChangeExtensions.ValidateUserGroupsChange(command.Change);

        var user = await userRepository.GetByGuidAsync(command.UserGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(user, command.UserGuid, EntityType.Actor);

        actor.ThrowIfWriteAccessDenied(user.Actor);

        foreach (var userGroupGuid in toAdd)
        {
            var userGroup = await userGroupRepository.GetByGuidAsync(userGroupGuid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(userGroup, userGroupGuid);

            actor.ThrowIfAccessDenied(userGroup);

            await actor.ThrowIfMissingInheritedPermissionsAsync(userGroup, userGroupRepository, cancellationToken);

            user.AddUserGroup(userGroup);
        }

        foreach (var userGroupGuid in toRemove)
        {
            var userGroup = await userGroupRepository.GetByGuidAsync(userGroupGuid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(userGroup, userGroupGuid);

            actor.ThrowIfAccessDenied(userGroup);

            user.RemoveUserGroup(userGroup.Guid);
        }

        userEventRepository.Add(UserEvent.NewUserGroupsChangedEvent(user.Actor, timeProvider.GetUtcNow(), actor.Guid));
    }
}

using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.UserGroups;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.UserGroups;

public sealed record UserGroupUpdateCommand(
    Guid UserGroupGuid, UserGroupUpdateDto Update
) : ICommand;

public sealed class UserGroupUpdateCommandHandler(
    IActorRepository actorRepository,
    UserGroupService userGroupService,
    IUserGroupRepository userGroupRepository,
    ICurrentActor currentActor,
    IUserGroupEventRepository userGroupEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<UserGroupUpdateCommand>
{
    public async Task HandleAsync(
        UserGroupUpdateCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.EditUserGroup);

        var userGroup = await userGroupRepository.GetByGuidAsync(command.UserGroupGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(userGroup, command.UserGroupGuid);

        actor.ThrowIfWriteAccessDenied(userGroup);

        // Only the names of the fields that were asked to change are recorded, never their values.
        var changedFields = new List<string>();

        if (command.Update.Nameid is not null && userGroup.Nameid != command.Update.Nameid)
        {
            await userGroupService.ValidateUserGroupNameidIsAvailableAsync(command.Update.Nameid.Value, cancellationToken);

            userGroup.Nameid = command.Update.Nameid.Value;
            changedFields.Add("nameid");
        }

        if (command.Update.Description is { } description)
        {
            userGroup.Description = description;
            changedFields.Add("description");
        }

        if (changedFields.Count > 0)
        {
            userGroupEventRepository.Add(UserGroupEvent.NewEditedEvent(userGroup, changedFields, timeProvider.GetUtcNow(), actor.Guid));
        }
    }
}

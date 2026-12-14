using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.UserGroups;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Events;
using Fargo.Core.Informations;

namespace Fargo.Application.Commands.UserGroups;

public sealed record UserGroupCreateCommand(UserGroupCreateDto Create) : ICommand<Guid>;

public sealed class UserGroupCreateCommandHandler(
    IActorRepository actorRepository,
    UserGroupService userGroupService,
    IUserGroupRepository userGroupRepository,
    IPartitionRepository partitionRepository,
    ICurrentActor currentActor,
    IUserGroupEventRepository userGroupEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<UserGroupCreateCommand, Guid>
{
    public async Task<Guid> HandleAsync(
        UserGroupCreateCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.CreateUserGroup);

        await userGroupService.ValidateUserGroupNameidIsAvailableAsync(command.Create.Nameid, cancellationToken);

        var userGroup = UserGroup.CreateUserGroup(command.Create.Nameid);

        userGroup.Description = command.Create.Description ?? Description.Empty;

        if (command.Create.IsActive is true)
        {
            userGroup.Activate();
        }
        else if (command.Create.IsActive is false)
        {
            userGroup.Deactivate();
        }

        if (command.Create.ParentUserGroup is { } parentUserGroupGuid)
        {
            var parentUserGroup = await userGroupRepository.GetByGuidAsync(parentUserGroupGuid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(parentUserGroup, parentUserGroupGuid);

            actor.ThrowIfPermissionDenied(ActionType.ChangeUserGroupParent);

            actor.ThrowIfAccessDenied(parentUserGroup);

            await actor.ThrowIfMissingInheritedPermissionsAsync(parentUserGroup, userGroupRepository, cancellationToken);

            userGroup.SetParentUserGroup(parentUserGroup);
        }

        if (command.Create.PermissionsToAdd is { Count: > 0 } permissions)
        {
            actor.ThrowIfPermissionDenied(ActionType.ChangeUserGroupPermissions);

            var requestedActions = permissions.Distinct();

            foreach (var action in requestedActions)
            {
                actor.ThrowIfPermissionDenied(action);

                userGroup.AddPermission(action);
            }
        }

        if (command.Create.PartitionsToAdd is { Count: > 0 } partitions)
        {
            actor.ThrowIfPermissionDenied(ActionType.ChangeUserGroupPartitions);

            foreach (var partitionGuid in partitions.Distinct())
            {
                var partition = await partitionRepository.GetByGuidAsync(partitionGuid, cancellationToken);

                EntityNotFoundFargoApplicationException.ThrowIfNull(partition, partitionGuid);

                actor.ThrowIfAccessDenied(partition);

                userGroup.AddPartition(partition);
            }
        }
        else
        {
            foreach (var defaultPartition in await actor.ResolveDefaultPartitionsAsync(actorRepository, partitionRepository, cancellationToken))
            {
                userGroup.AddPartition(defaultPartition);
            }
        }

        if (command.Create.PartitionAccessesToAdd is { Count: > 0 } partitionAccessesToAdd)
        {
            actor.ThrowIfPermissionDenied(ActionType.ChangeUserGroupPartitions);

            foreach (var partitionGuid in partitionAccessesToAdd.Distinct())
            {
                var partition = await partitionRepository.GetByGuidAsync(partitionGuid, cancellationToken);

                EntityNotFoundFargoApplicationException.ThrowIfNull(partition, partitionGuid);

                actor.ThrowIfAccessDenied(partition);

                userGroup.AddPartitionAccess(partition);
            }
        }

        userGroupRepository.Add(userGroup);

        userGroupEventRepository.Add(UserGroupEvent.NewCreatedEvent(userGroup, timeProvider.GetUtcNow(), actor.Guid));

        return userGroup.Guid;
    }
}

using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Informations;
using System.Linq.Expressions;

namespace Fargo.Application.Dtos.Users;

public sealed record UserDto(
    Guid Guid,
    Nameid Nameid,
    FirstName? FirstName,
    LastName? LastName,
    Description Description,
    bool IsActive,
    bool IsAdmin,
    UserAuthenticationDto Authentication,
    IReadOnlyCollection<ActionType> Permissions,
    IReadOnlyCollection<Guid> Partitions,
    IReadOnlyCollection<Guid> PartitionAccesses,
    IReadOnlyCollection<Guid> UserGroups
);

public static class UserDtoMappings
{
    public static readonly Expression<Func<User, UserDto>> Projection = user => new UserDto(
        user.ActorGuid,
        new Nameid((string)user.Actor.Name),
        user.FirstName,
        user.LastName,
        user.Actor.Description,
        user.Actor.IsActive,
        user.ActorGuid == FargoCoreWellKnowGuids.AdminUserGuid,
        new UserAuthenticationDto(
            user.Authentication.DefaultPasswordExpirationPeriod,
            user.Authentication.RequirePasswordChangeAt),
        user.Actor.PermissionGrants.Select(grant => grant.ActionType).ToArray(),
        user.Actor.Partitions.Select(partition => partition.PartitionGuid).ToArray(),
        user.Actor.PartitionAccesses.Select(access => access.PartitionGuid).ToArray(),
        user.UserGroupMemberships.Select(group => group.UserGroupGuid).ToArray()
    );
}

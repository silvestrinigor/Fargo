using Fargo.Core.Common;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Informations;
using System.Linq.Expressions;

namespace Fargo.Application.Dtos.Users;

/// <summary>
/// What a user list returns: the user's own columns and the groups it belongs to, without the authentication
/// settings, permissions, partitions and partition accesses. <see cref="UserDto"/>, from the get-by-guid query, has the rest.
/// </summary>
public sealed record UserSummaryDto(
    Guid Guid,
    Nameid Nameid,
    FirstName? FirstName,
    LastName? LastName,
    Description Description,
    bool IsActive,
    bool IsAdmin,
    IReadOnlyCollection<Guid> UserGroups
);

public static class UserSummaryDtoMappings
{
    /// <summary>
    /// Expression tree, so the query provider can translate it to SQL. It reads the user, its actor row and its
    /// user group memberships, not the permissions or partitions.
    /// </summary>
    public static readonly Expression<Func<User, UserSummaryDto>> Projection = user => new UserSummaryDto(
        user.ActorGuid,
        new Nameid((string)user.Actor.Name),
        user.FirstName,
        user.LastName,
        user.Actor.Description,
        user.Actor.IsActive,
        user.ActorGuid == FargoCoreWellKnowGuids.AdminUserGuid,
        user.UserGroupMemberships.Select(group => group.UserGroupGuid).ToArray()
    );
}

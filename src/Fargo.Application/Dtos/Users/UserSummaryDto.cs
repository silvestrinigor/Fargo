using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Informations;
using System.Linq.Expressions;
using Fargo.Core.Common;

namespace Fargo.Application.Dtos.Users;

/// <summary>
/// What a user list returns: the user's own columns, without the authentication settings, permissions, partitions,
/// partition accesses and user groups. <see cref="UserDto"/>, from the get-by-guid query, has the rest.
/// </summary>
public sealed record UserSummaryDto(
    Guid Guid,
    Nameid Nameid,
    FirstName? FirstName,
    LastName? LastName,
    Description Description,
    bool IsActive,
    bool IsAdmin
);

public static class UserSummaryDtoMappings
{
    /// <summary>
    /// Expression tree, so the query provider can translate it to SQL. It reads only the user and its actor row, not the
    /// collections.
    /// </summary>
    public static readonly Expression<Func<User, UserSummaryDto>> Projection = user => new UserSummaryDto(
        user.ActorGuid,
        user.Actor.Nameid,
        user.FirstName,
        user.LastName,
        user.Actor.Description,
        user.Actor.IsActive,
        user.ActorGuid == FargoCoreWellKnowGuids.AdminUserGuid
    );
}

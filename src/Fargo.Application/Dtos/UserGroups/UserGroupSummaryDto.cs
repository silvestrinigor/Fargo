using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Informations;
using System.Linq.Expressions;

namespace Fargo.Application.Dtos.UserGroups;

/// <summary>
/// What a user group list returns: the group's own columns, without the permissions, partitions and partition accesses.
/// <see cref="UserGroupDto"/>, from the get-by-guid query, has the rest.
/// </summary>
public sealed record UserGroupSummaryDto(
    Guid Guid,
    Nameid Nameid,
    Description Description,
    bool IsActive,
    bool IsAdminUserGroup,
    Guid? ParentUserGroup
);

public static class UserGroupSummaryDtoMappings
{
    /// <summary>
    /// Expression tree, so the query provider can translate it to SQL. It reads only the group's own columns.
    /// </summary>
    public static readonly Expression<Func<UserGroup, UserGroupSummaryDto>> Projection = userGroup => new UserGroupSummaryDto(
        userGroup.Guid,
        userGroup.Nameid,
        userGroup.Description,
        userGroup.IsActive,
        userGroup.IsAdministrators,
        userGroup.ParentUserGroupGuid
    );
}

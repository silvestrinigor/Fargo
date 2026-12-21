using Fargo.Application.Dtos;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Informations;
using System.Linq.Expressions;

namespace Fargo.Application.Dtos.UserGroups;

public sealed record UserGroupDto(
    Guid Guid,
    Nameid Nameid,
    Description Description,
    bool IsActive,
    bool IsAdminUserGroup,
    Guid? ParentUserGroup,
    IReadOnlyCollection<ActionType> Permissions,
    IReadOnlyCollection<Guid> Partitions,
    IReadOnlyCollection<Guid> PartitionAccesses,
    IReadOnlyCollection<PermissionRuleDto> PermissionRules,
    IReadOnlyCollection<PartitionAccessRuleDto> PartitionAccessRules
);

public static class UserGroupDtoMappings
{
    public static readonly Expression<Func<UserGroup, UserGroupDto>> Projection = userGroup => new UserGroupDto(
        userGroup.Guid,
        new Nameid((string)userGroup.Name),
        userGroup.Description,
        userGroup.IsActive,
        userGroup.IsAdministrators,
        userGroup.ParentUserGroupGuid,
        userGroup.PermissionGrants.Where(grant => !grant.IsDenied).Select(grant => grant.ActionType).ToArray(),
        userGroup.Partitions.Select(partition => partition.PartitionGuid).ToArray(),
        userGroup.PartitionAccesses.Where(access => !access.IsDenied).Select(partition => partition.PartitionGuid).ToArray(),
        userGroup.PermissionGrants.Select(grant => new PermissionRuleDto(grant.ActionType, grant.IsDenied)).ToArray(),
        userGroup.PartitionAccesses.Select(access => new PartitionAccessRuleDto(
            access.PartitionGuid, access.AccessType, access.IsDenied)).ToArray()
    );
}

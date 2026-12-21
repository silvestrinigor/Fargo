using Fargo.Application.Dtos;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.ServiceAccounts;
using System.Linq.Expressions;

namespace Fargo.Application.Dtos.ServiceAccounts;

/// <summary>Never exposes the secret.</summary>
public sealed record ServiceAccountDto(
    Guid Guid,
    string ClientId,
    string Description,
    bool IsActive,
    IReadOnlyCollection<ActionType> Permissions,
    IReadOnlyCollection<Guid> PartitionGuids,
    IReadOnlyCollection<Guid> PartitionAccessGuids,
    IReadOnlyCollection<PermissionRuleDto> PermissionRules,
    IReadOnlyCollection<PartitionAccessRuleDto> PartitionAccessRules
);

public static class ServiceAccountDtoMappings
{
    /// <summary>
    /// Translated to SQL by EF Core, so reads materialize without loading the aggregate. The value
    /// objects are cast to string through their registered value converters.
    /// </summary>
    public static readonly Expression<Func<ServiceAccount, ServiceAccountDto>> Projection = account => new ServiceAccountDto(
        account.ActorGuid,
        (string)account.Actor.Name,
        (string)account.Actor.Description,
        account.Actor.IsActive,
        account.Actor.PermissionGrants.Where(grant => !grant.IsDenied).Select(grant => grant.ActionType).ToArray(),
        account.Actor.Partitions.Select(partition => partition.PartitionGuid).ToArray(),
        account.Actor.PartitionAccesses.Where(access => !access.IsDenied).Select(access => access.PartitionGuid).ToArray(),
        account.Actor.PermissionGrants.Select(grant => new PermissionRuleDto(grant.ActionType, grant.IsDenied)).ToArray(),
        account.Actor.PartitionAccesses.Select(access => new PartitionAccessRuleDto(
            access.PartitionGuid, access.AccessType, access.IsDenied)).ToArray());
}

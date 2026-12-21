using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Dtos.Users;

public enum AuthorizationState
{
    Undefined = 0,
    Granted = 1,
    Denied = 2,
}

/// <summary>
/// One direct or user-group record that contributed to an authorization decision.
/// </summary>
public sealed record AuthorizationSourceDto(
    Guid? UserGroupGuid,
    AuthorizationState State,
    PartitionAccessType? AccessType = null,
    Guid? PartitionGuid = null,
    bool DeterminesEffectiveState = false
);

public sealed record ResolvedPermissionDto(
    ActionType Permission,
    AuthorizationState DirectState,
    AuthorizationState EffectiveState,
    bool IsImplicit,
    IReadOnlyCollection<AuthorizationSourceDto> Sources
);

public sealed record ResolvedPartitionAccessDto(
    Guid PartitionGuid,
    AuthorizationState DirectState,
    PartitionAccessType? DirectAccessType,
    AuthorizationState EffectiveState,
    PartitionAccessType? EffectiveAccessType,
    bool IsImplicit,
    bool IsInherited,
    Guid? ResolvedFromPartitionGuid,
    IReadOnlyCollection<AuthorizationSourceDto> Sources
);

/// <summary>
/// A user's configured authorization resolved with its active user groups. Partition rows are limited to partitions
/// visible to the caller; every permission is returned, including undefined ones.
/// </summary>
public sealed record UserResolvedAuthorizationDto(
    Guid UserGuid,
    bool IsActive,
    IReadOnlyCollection<ResolvedPermissionDto> Permissions,
    IReadOnlyCollection<ResolvedPartitionAccessDto> PartitionAccesses
);

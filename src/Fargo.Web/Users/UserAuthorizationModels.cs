using Fargo.Web.Common;

namespace Fargo.Web.Users;

public enum AuthorizationStateView
{
    Undefined = 0,
    Granted = 1,
    Denied = 2,
}

public sealed record PermissionAuthorizationView(
    int Permission,
    AuthorizationStateView DirectState,
    AuthorizationStateView EffectiveState,
    bool IsImplicit,
    IReadOnlyList<NamedReference>? Sources = null);

public sealed record PartitionAuthorizationView(
    NamedReference Partition,
    AuthorizationStateView DirectState,
    int? DirectAccessType,
    AuthorizationStateView EffectiveState,
    int? EffectiveAccessType,
    bool IsImplicit,
    bool IsInherited);

public sealed record UserAuthorizationView(
    IReadOnlyList<PermissionAuthorizationView> Permissions,
    IReadOnlyList<PartitionAuthorizationView> Partitions);

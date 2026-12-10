using Fargo.Core.Entities.Actors;

namespace Fargo.RealtimeHub.Connections;

/// <summary>
/// What an actor may see: its partitions and its permissions, resolved together so a reader never sees a mix of two
/// resolutions.
/// </summary>
public sealed record RealtimeAccess(IReadOnlySet<Guid> PartitionGuids, IReadOnlySet<ActionType> Permissions)
{
    public static RealtimeAccess Of(SecurityPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        return new RealtimeAccess(principal.PartitionAccessGuids, principal.Permissions);
    }
}

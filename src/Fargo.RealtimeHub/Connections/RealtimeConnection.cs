using Fargo.Core.Entities.Actors;

namespace Fargo.RealtimeHub.Connections;

/// <summary>
/// One open hub connection and the access of the actor behind it.
/// </summary>
public sealed class RealtimeConnection(
    string connectionId,
    Guid actorGuid,
    ActorType actorType,
    RealtimeAccess access,
    Action abort)
{
    private RealtimeAccess access = access;

    public string ConnectionId { get; } = connectionId;

    public Guid ActorGuid { get; } = actorGuid;

    public ActorType ActorType { get; } = actorType;

    /// <summary>
    /// The partitions and permissions of the actor, as last resolved. Replaced as a whole by <see cref="UpdateAccess"/>,
    /// so a reader that keeps the reference sees one consistent snapshot.
    /// </summary>
    public RealtimeAccess Access => Volatile.Read(ref access);

    public IReadOnlySet<Guid> PartitionAccessGuids => Access.PartitionGuids;

    public void UpdateAccess(RealtimeAccess newAccess)
    {
        ArgumentNullException.ThrowIfNull(newAccess);

        Volatile.Write(ref access, newAccess);
    }

    /// <summary>
    /// Whether the actor can access at least one of the given partitions; an entity with no partitions is
    /// visible to nobody.
    /// </summary>
    /// <remarks>
    /// Mirrors the API's read filter. Stricter on purpose than
    /// <see cref="SecurityPrincipal.HasAccess(Core.Entities.Partitions.IPartitionedGuidsReadOnly)"/>,
    /// which accepts an entity with no partitions, so a connection never learns about something it could
    /// not read.
    /// </remarks>
    public bool CanSee(IReadOnlyCollection<Guid> partitionGuids)
    {
        ArgumentNullException.ThrowIfNull(partitionGuids);

        var partitionAccess = PartitionAccessGuids;

        foreach (var partitionGuid in partitionGuids)
        {
            if (partitionAccess.Contains(partitionGuid))
            {
                return true;
            }
        }

        return false;
    }

    public void Abort() => abort();
}

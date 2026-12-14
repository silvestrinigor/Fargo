namespace Fargo.Core.Entities.Actors;

public interface IActorRepository
{
    /// <summary>
    /// The actor's effective permissions, including those inherited from user groups, and its partition accesses
    /// expanded down the partition tree. Returns <see langword="null"/> when no actor of that type exists or the
    /// actor is inactive. Deactivation must take effect immediately.
    /// </summary>
    Task<ResolvedActor?> GetResolvedActorAsync(Guid actorGuid, ActorType actorType, CancellationToken cancellationToken = default);

    /// <summary>
    /// The partitions granted to the actor itself (for a user, also through its user groups), without expanding
    /// down the partition tree. Empty when the actor does not exist or is inactive.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> GetGrantedPartitionAccessGuidsAsync(Guid actorGuid, ActorType actorType, CancellationToken cancellationToken = default);
}

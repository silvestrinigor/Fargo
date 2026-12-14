using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;

namespace Fargo.Application.Common.Actors;

/// <summary>
/// The actor is not granted access to any partition, so it has nowhere to put the entity it is creating.
/// </summary>
public sealed class ActorWithoutPartitionAccessFargoApplicationException : FargoApplicationException
{
    public Guid ActorGuid { get; }

    public ActorType ActorType { get; }

    public ActorWithoutPartitionAccessFargoApplicationException(Guid actorGuid, ActorType actorType)
        : base(
            $"Actor '{actorGuid}' of type '{actorType}' has no partition access, so it cannot create an entity without giving it a partition.",
            FargoErrorType.AccessDenied)
    {
        ActorGuid = actorGuid;
        ActorType = actorType;
    }
}

public static class DefaultPartitionsExtensions
{
    /// <summary>
    /// The partitions to put a new entity in when the request names none: those granted to the actor itself (for a user,
    /// also through its user groups), not the ones it reaches through the partition hierarchy. The global partition is left
    /// out, because every entity is created in it.
    /// </summary>
    /// <exception cref="ActorWithoutPartitionAccessFargoApplicationException">The actor is granted no partition.</exception>
    public static async Task<IReadOnlyCollection<Partition>> ResolveDefaultPartitionsAsync(
        this ResolvedActor actor,
        IActorRepository actorRepository,
        IPartitionRepository partitionRepository,
        CancellationToken cancellationToken = default)
    {
        var granted = await actorRepository.GetGrantedPartitionAccessGuidsAsync(
            actor.Guid, actor.ActorType, cancellationToken);

        if (granted.Count == 0)
        {
            throw new ActorWithoutPartitionAccessFargoApplicationException(actor.Guid, actor.ActorType);
        }

        var partitions = new List<Partition>();

        foreach (var partitionGuid in granted.Where(g => g != FargoCoreWellKnowGuids.GlobalPartitionGuid).Distinct())
        {
            var partition = await partitionRepository.GetByGuidAsync(partitionGuid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(partition, partitionGuid);

            partitions.Add(partition);
        }

        return partitions;
    }
}

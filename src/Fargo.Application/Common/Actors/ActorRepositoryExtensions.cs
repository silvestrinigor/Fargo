using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Common.Actors;

public static class ActorRepositoryExtensions
{
    public static async Task<ResolvedActor> ResolveCurrentActorOrThrowAsync(
        this IActorRepository actorRepository,
        ICurrentActor currentActor,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.GetResolvedActorAsync(
            currentActor.Guid, currentActor.ActorType, cancellationToken);

        ActorNotFoundFargoApplicationException.ThrowIfNull(actor, currentActor.Guid, currentActor.ActorType);

        return actor;
    }
}

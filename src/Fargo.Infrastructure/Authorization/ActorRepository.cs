using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.ServiceAccounts;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Infrastructure.Caching;

namespace Fargo.Infrastructure.Authorization;

/// <summary>
/// Checks the actor uncached on every call, then serves its permissions and partition accesses from
/// the <see cref="IActorAuthorizationCache"/>, keyed by the authorization stamp, or from the database
/// after something that affects authorization changed.
/// </summary>
public sealed class ActorRepository(
    ActorAuthorizationStateReader stateReader,
    IActorAuthorizationCache cache,
    IActorAuthorizationLoader authorizationLoader) : IActorRepository
{
    public async Task<ResolvedActor?> GetResolvedActorAsync(
        Guid actorGuid,
        ActorType actorType,
        CancellationToken cancellationToken = default)
    {
        var state = await stateReader.GetAsync(actorGuid, actorType, cancellationToken);

        if (state is not { IsActive: true })
        {
            return null;
        }

        // Without a stamp a cached entry could never be invalidated, so read directly.
        var cached = state.AuthorizationStamp == Guid.Empty
            ? await LoadAsync(actorType, actorGuid, cancellationToken)
            : await cache.GetOrCreateAsync(
                new ActorAuthorizationCacheKey(actorType, actorGuid, state.AuthorizationStamp),
                ct => LoadAsync(actorType, actorGuid, ct),
                cancellationToken);

        return new ResolvedActor(
            actorGuid,
            actorType,
            cached.Permissions,
            cached.PartitionAccessGuids,
            cached.WritablePartitionAccessGuids,
            cached.GrantedPartitionAccessGuids);
    }

    private async Task<CachedActorAuthorization> LoadAsync(
        ActorType actorType,
        Guid actorGuid,
        CancellationToken cancellationToken)
    {
        var resolved = await authorizationLoader.ResolveAsync(actorGuid, actorType, cancellationToken);

        return new CachedActorAuthorization(
            [.. resolved.Permissions],
            [.. resolved.ReadablePartitionGuids],
            [.. resolved.WritablePartitionGuids],
            [.. resolved.GrantedPartitionGuids]);
    }
}

using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Identity;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.Identity;

public sealed record IdentityAccessQuery : IQuery<IdentityAccessDto>;

/// <remarks>
/// Requires no permission: an actor can always read its own access. Clients use it to decide which options to offer.
/// </remarks>
public sealed class IdentityAccessQueryHandler(
    IActorRepository actorRepository,
    ICurrentActor currentActor
) : IQueryHandler<IdentityAccessQuery, IdentityAccessDto>
{
    public async Task<IdentityAccessDto> HandleAsync(IdentityAccessQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        return new IdentityAccessDto(
            actor.Guid,
            actor.ActorType,
            [.. actor.Permissions.Order()],
            [.. actor.PartitionAccessGuids.Order()]);
    }
}

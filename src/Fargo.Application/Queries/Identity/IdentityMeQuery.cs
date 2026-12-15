using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Identity;
using Fargo.Application.Persistence.Repositories;

namespace Fargo.Application.Queries.Identity;

public sealed record IdentityMeQuery : IQuery<IdentityMeDto>;

/// <remarks>
/// Requires no permission and ignores partition access: a user can always read their own identity.
/// </remarks>
/// <exception cref="ActorNotFoundFargoApplicationException">The current actor is not a user.</exception>
public sealed class IdentityMeQueryHandler(
    IUserQueryRepository userRepository,
    ICurrentActor currentActor
) : IQueryHandler<IdentityMeQuery, IdentityMeDto>
{
    public async Task<IdentityMeDto> HandleAsync(IdentityMeQuery query, CancellationToken cancellationToken = default)
        => await userRepository.GetIdentityAsync(currentActor.Guid, cancellationToken)
            ?? throw new ActorNotFoundFargoApplicationException(currentActor.Guid, currentActor.ActorType);
}

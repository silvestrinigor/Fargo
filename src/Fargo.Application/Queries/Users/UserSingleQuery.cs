using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Users;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.Users;

public sealed record UserSingleQuery(Guid UserGuid) : IQuery<UserDto?>;

public sealed class UserSingleQueryHandler(
    IActorRepository actorRepository,
    IUserQueryRepository userRepository,
    ICurrentActor currentActor
) : IQueryHandler<UserSingleQuery, UserDto?>
{
    public async Task<UserDto?> HandleAsync(
        UserSingleQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.GetResolvedActorAsync(currentActor.Guid, currentActor.ActorType, cancellationToken);

        ActorNotFoundFargoApplicationException.ThrowIfNull(actor, currentActor.Guid, currentActor.ActorType);

        // Reading your own profile needs no read permission.
        if (query.UserGuid != actor.Guid)
        {
            actor.ThrowIfPermissionDenied(ActionType.ReadUser);
        }

        var user = await userRepository.GetInfoByGuidAsync(
            query.UserGuid,
            actor.PartitionAccessGuids,
            cancellationToken);

        return user;
    }
}

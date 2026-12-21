using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Users;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.Users;

public sealed record UserResolvedAuthorizationQuery(Guid UserGuid) : IQuery<UserResolvedAuthorizationDto?>;

public sealed class UserResolvedAuthorizationQueryHandler(
    IActorRepository actorRepository,
    IUserQueryRepository userRepository,
    IUserResolvedAuthorizationQueryRepository authorizationRepository,
    ICurrentActor currentActor
) : IQueryHandler<UserResolvedAuthorizationQuery, UserResolvedAuthorizationDto?>
{
    public async Task<UserResolvedAuthorizationDto?> HandleAsync(
        UserResolvedAuthorizationQuery query,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        if (query.UserGuid != actor.Guid)
        {
            actor.ThrowIfPermissionDenied(ActionType.ReadUser);
        }

        var visible = await userRepository.GetInfoByGuidAsync(
            query.UserGuid, actor.PartitionAccessGuids, cancellationToken);

        if (visible is null)
        {
            return null;
        }

        return await authorizationRepository.GetAsync(
            query.UserGuid, actor.PartitionAccessGuids, cancellationToken);
    }
}

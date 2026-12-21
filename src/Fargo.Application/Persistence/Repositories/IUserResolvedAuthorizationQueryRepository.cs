using Fargo.Application.Dtos.Users;

namespace Fargo.Application.Persistence.Repositories;

public interface IUserResolvedAuthorizationQueryRepository
{
    Task<UserResolvedAuthorizationDto?> GetAsync(
        Guid userGuid,
        IReadOnlyCollection<Guid> visiblePartitionGuids,
        CancellationToken cancellationToken = default);
}

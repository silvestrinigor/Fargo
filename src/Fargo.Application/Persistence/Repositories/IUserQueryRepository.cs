using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Identity;
using Fargo.Application.Dtos.Users;

namespace Fargo.Application.Persistence.Repositories;

public interface IUserQueryRepository
{
    /// <summary>
    /// Reads the user without any partition filter, for the user reading their own identity.
    /// </summary>
    Task<IdentityMeDto?> GetIdentityAsync(Guid userGuid, CancellationToken cancellationToken = default);

    Task<UserDto?> GetInfoByGuidAsync(
        Guid userGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Ordered by <paramref name="sort"/>, or by nameid then guid when it is null.
    /// </summary>
    /// <param name="search">Case-insensitive text matched against the user nameid, or a full GUID.</param>
    Task<PagedResult<UserSummaryDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Sort? sort = null,
        string? search = null,
        IReadOnlyCollection<Guid>? guids = null,
        IReadOnlyCollection<Guid>? userGroupGuids = null,
        bool? ungrouped = null,
        bool? withoutVisibleGroup = null,
        CancellationToken cancellationToken = default
    );
}

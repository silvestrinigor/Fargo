using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.UserGroups;

namespace Fargo.Application.Persistence.Repositories;

public interface IUserGroupQueryRepository
{
    Task<UserGroupDto?> GetInfoByGuidAsync(
        Guid userGroupGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default);

    Task<PagedResult<UserGroupSummaryDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Sort? sort = null,
        string? search = null,
        IReadOnlyCollection<Guid>? guids = null,
        Guid? parentUserGroupGuid = null,
        bool? rootsOnly = null,
        bool? withoutVisibleParentGroup = null,
        CancellationToken cancellationToken = default);
}

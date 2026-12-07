using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.UserGroups;
using Fargo.Core.Events;

namespace Fargo.Application.Persistence.Repositories;

public interface IUserGroupEventQueryRepository
{
    /// <summary>
    /// Oldest first unless <paramref name="sort"/> says otherwise (allowed fields: occurredat, usergroupeventtype,
    /// usergroupguid). Null <c>childOfAnyOfThesePartitions</c> applies no partition filter and an empty collection
    /// matches nothing; <paramref name="periodStart"/> and <paramref name="periodEnd"/> are inclusive.
    /// </summary>
    Task<PagedResult<UserGroupEventDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Guid? userGroupGuid = null,
        UserGroupEventType? eventType = null,
        Guid? actorGuid = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default
    );
}

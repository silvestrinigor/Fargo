using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Users;
using Fargo.Core.Events;

namespace Fargo.Application.Persistence.Repositories;

public interface IUserEventQueryRepository
{
    /// <summary>
    /// Oldest first unless <paramref name="sort"/> says otherwise (allowed fields: occurredat, usereventtype,
    /// userguid). Null <c>childOfAnyOfThesePartitions</c> applies no partition filter and an empty collection
    /// matches nothing; <paramref name="periodStart"/> and <paramref name="periodEnd"/> are inclusive.
    /// </summary>
    Task<PagedResult<UserEventDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Guid? userGuid = null,
        UserEventType? eventType = null,
        Guid? actorGuid = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default
    );
}

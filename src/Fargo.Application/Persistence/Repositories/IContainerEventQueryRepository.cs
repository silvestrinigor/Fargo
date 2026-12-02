using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Containers;
using Fargo.Core.Events;

namespace Fargo.Application.Persistence.Repositories;

public interface IContainerEventQueryRepository
{
    /// <summary>
    /// Oldest first unless <paramref name="sort"/> says otherwise (allowed fields: occurredat, containereventtype,
    /// containerguid). Null <c>childOfAnyOfThesePartitions</c> applies no partition filter and an empty collection
    /// matches nothing; the events of a container are visible through the partitions of the item.
    /// <paramref name="periodStart"/> and <paramref name="periodEnd"/> are inclusive.
    /// </summary>
    Task<PagedResult<ContainerEventDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Guid? containerGuid = null,
        ContainerEventType? eventType = null,
        Guid? actorGuid = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default
    );
}
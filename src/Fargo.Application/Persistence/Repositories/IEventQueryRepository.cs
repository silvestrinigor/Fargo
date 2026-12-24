using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Events;
using Fargo.Core.Events;

namespace Fargo.Application.Persistence.Repositories;

public interface IEventQueryRepository
{
    /// <summary>
    /// One paged list of the events of the given kinds, across kinds, each kind restricted to what the actor can
    /// access through <paramref name="partitionAccess"/>. Newest-first is the caller's job through
    /// <paramref name="sort"/>; the default is oldest first (allowed fields: occurredat, kind).
    /// </summary>
    /// <param name="kinds">The event kinds to list. Empty matches nothing.</param>
    /// <param name="partitionAccess">
    /// The partitions the actor can access; each kind is filtered by it the way that kind's own list is.
    /// </param>
    /// <param name="eventType">
    /// The kind's own event type number, applied only when <paramref name="kinds"/> holds exactly one kind; ignored
    /// otherwise. The caller enforces that rule.
    /// </param>
    /// <param name="entityGuid">
    /// Keeps only the events of this entity: the subject of each kind, and the container or the article for a stock
    /// event. <paramref name="periodStart"/> and <paramref name="periodEnd"/> are inclusive.
    /// </param>
    /// <param name="correlationGuid">
    /// Keeps only the item and stock events of this operation; other kinds are left out when it is set.
    /// </param>
    Task<PagedResult<EventSummaryDto>> GetManyInfoAsync(
        IReadOnlySet<EventType> kinds,
        IReadOnlyCollection<Guid> partitionAccess,
        Pagination pagination,
        int? eventType = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Guid? entityGuid = null,
        Guid? correlationGuid = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default);
}

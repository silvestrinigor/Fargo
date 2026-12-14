using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Containers;
using Fargo.Core.Events;

namespace Fargo.Application.Persistence.Repositories;

public interface IItemEventQueryRepository
{
    /// <summary>
    /// Oldest first unless <paramref name="sort"/> says otherwise (allowed fields: occurredat, itemeventtype,
    /// itemguid). Null <c>childOfAnyOfThesePartitions</c> applies no partition filter and an empty collection
    /// matches nothing; the events of an item are visible through the partitions of the item.
    /// <paramref name="periodStart"/> and <paramref name="periodEnd"/> are inclusive. Events at the same instant list a
    /// stock decrease before an increase, so a move reads origin first.
    /// </summary>
    Task<PagedResult<ItemEventDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Guid? itemGuid = null,
        ItemEventType? eventType = null,
        Guid? actorGuid = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        Guid? articleGuid = null,
        Guid? correlationGuid = null,
        CancellationToken cancellationToken = default
    );
}

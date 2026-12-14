using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Stock;
using Fargo.Core.Events;

namespace Fargo.Application.Persistence.Repositories;

public interface IStockEventQueryRepository
{
    /// <summary>
    /// Oldest first unless <paramref name="sort"/> says otherwise (allowed fields: occurredat, stockeventtype,
    /// containerguid). Null <c>childOfAnyOfThesePartitions</c> applies no partition filter and an empty collection
    /// matches nothing; the stock events of a container are visible through the partitions of the container.
    /// <paramref name="periodStart"/> and <paramref name="periodEnd"/> are inclusive. Events at the same instant list a
    /// stock decrease before an increase, so a move reads origin first.
    /// </summary>
    Task<PagedResult<StockEventDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Guid? containerGuid = null,
        Guid? articleGuid = null,
        StockEventType? eventType = null,
        Guid? actorGuid = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        Guid? correlationGuid = null,
        CancellationToken cancellationToken = default
    );
}

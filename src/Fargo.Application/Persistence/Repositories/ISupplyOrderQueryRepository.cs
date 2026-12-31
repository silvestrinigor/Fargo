using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.SupplyOrders;
using Fargo.Core.Entities.SupplyOrders;

namespace Fargo.Application.Persistence.Repositories;

public interface ISupplyOrderQueryRepository
{
    Task<SupplyOrderDto?> GetInfoByGuidAsync(
        Guid supplyOrderGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The receiving operations recorded against the order, oldest first. <see langword="null"/> when the order does
    /// not exist or is not accessible under the partition filter.
    /// </summary>
    Task<IReadOnlyCollection<SupplyOrderReceiptDto>?> GetReceiptsAsync(
        Guid supplyOrderGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// <paramref name="search"/> is a case-insensitive match over the reference and description, or a full GUID.
    /// </summary>
    Task<PagedResult<SupplyOrderSummaryDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        SupplyOrderStatus? status = null,
        Sort? sort = null,
        string? search = null,
        IReadOnlyCollection<Guid>? guids = null,
        CancellationToken cancellationToken = default);
}

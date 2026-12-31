using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.SupplyOrders;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.SupplyOrders;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class SupplyOrderRepository(FargoDbContext context)
    : ISupplyOrderRepository, ISupplyOrderQueryRepository
{
    public void Add(SupplyOrder supplyOrder) => context.SupplyOrders.Add(supplyOrder);

    public void Remove(SupplyOrder supplyOrder) => context.SupplyOrders.Remove(supplyOrder);

    public Task<SupplyOrder?> GetByGuidAsync(Guid supplyOrderGuid, CancellationToken cancellationToken = default)
    {
        return context.SupplyOrders
            .Include(order => order.Lines)
                .ThenInclude(line => line.Article)
            .Include(order => order.Partitions)
            .Include(order => order.ReceivingContainer)
            .AsSplitQuery()
            .SingleOrDefaultAsync(order => order.Guid == supplyOrderGuid, cancellationToken);
    }

    public Task<SupplyOrderDto?> GetInfoByGuidAsync(
        Guid supplyOrderGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default)
    {
        return ApplyPartitionFilter(context.SupplyOrders.AsNoTracking(), childOfAnyOfThesePartitions)
            .Where(order => order.Guid == supplyOrderGuid)
            .AsSplitQuery()
            .Select(SupplyOrderDtoMappings.Projection)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<SupplyOrderReceiptDto>?> GetReceiptsAsync(
        Guid supplyOrderGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default)
    {
        var orderAccessible = await ApplyPartitionFilter(context.SupplyOrders.AsNoTracking(), childOfAnyOfThesePartitions)
            .AnyAsync(order => order.Guid == supplyOrderGuid, cancellationToken);

        if (!orderAccessible)
        {
            return null;
        }

        return await context.SupplyOrderReceipts.AsNoTracking()
            .Where(receipt => receipt.SupplyOrderGuid == supplyOrderGuid)
            .OrderBy(receipt => receipt.ReceivedAt)
            .AsSplitQuery()
            .Select(SupplyOrderReceiptDtoMappings.Projection)
            .ToListAsync(cancellationToken);
    }

    private static readonly Sort DefaultSort = new("createdat", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<SupplyOrder, object?>>> SupplyOrderSortFields =
        new Dictionary<string, Expression<Func<SupplyOrder, object?>>>
        {
            ["guid"] = o => o.Guid,
            ["reference"] = o => o.Name,
            ["status"] = o => o.Status,
            ["createdat"] = o => o.CreatedAt,
            ["placedat"] = o => o.PlacedAt,
        };

    public async Task<PagedResult<SupplyOrderSummaryDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        SupplyOrderStatus? status = null,
        Sort? sort = null,
        string? search = null,
        IReadOnlyCollection<Guid>? guids = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = ApplyPartitionFilter(context.SupplyOrders.AsNoTracking(), childOfAnyOfThesePartitions);

        if (status is { } statusFilter)
        {
            queryFiltered = queryFiltered.Where(order => order.Status == statusFilter);
        }

        queryFiltered = ApplySearch(queryFiltered, search);

        // The API binds a missing guids parameter to an empty array, so empty means "no filter".
        if (guids is { Count: > 0 })
        {
            queryFiltered = queryFiltered.Where(o => guids.Contains(o.Guid));
        }

        var totalCount = await queryFiltered.CountAsync(cancellationToken);

        var orders = await queryFiltered
            .ApplySort(sort, SupplyOrderSortFields, DefaultSort, o => o.Guid)
            .WithPagination(pagination)
            .Select(SupplyOrderSummaryDtoMappings.Projection)
            .ToListAsync(cancellationToken);

        return new PagedResult<SupplyOrderSummaryDto>(
            orders,
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }

    internal static IQueryable<SupplyOrder> ApplyPartitionFilter(
        IQueryable<SupplyOrder> query,
        IReadOnlyCollection<Guid>? partitionGuids)
        => query.WherePartitionAccessible(
            partitionGuids,
            order => order.Partitions,
            partition => partition.PartitionGuid);

    internal static IQueryable<SupplyOrder> ApplySearch(IQueryable<SupplyOrder> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return query;
        }

        var term = search.Trim();
        var pattern = $"%{SearchPattern.Escape(term)}%";
        var isGuid = Guid.TryParse(term, out var guid);

        return query.Where(o =>
            EF.Functions.ILike((string)o.Name, pattern, SearchPattern.EscapeChar)
            || EF.Functions.ILike((string)o.Description, pattern, SearchPattern.EscapeChar)
            || (isGuid && o.Guid == guid));
    }
}

using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Stock;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class StockEventRepository(FargoDbContext context) : IStockEventRepository, IStockEventQueryRepository
{
    private static readonly Sort DefaultSort = new("occurredat", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<StockEvent, object?>>> SortFields =
        new Dictionary<string, Expression<Func<StockEvent, object?>>>
        {
            ["occurredat"] = e => e.OccurredAt,
            ["stockeventtype"] = e => e.StockEventType,
            ["containerguid"] = e => e.ContainerGuid,
        };

    public void Add(StockEvent stockEvent) => context.StockEvents.Add(stockEvent);

    public async Task<PagedResult<StockEventDto>> GetManyInfoAsync(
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
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = context.StockEvents
            .AsNoTracking()
            .WherePartitionAccessible(
                childOfAnyOfThesePartitions,
                e => e.Container.Partitions,
                partition => partition.PartitionGuid);

        if (containerGuid is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.ContainerGuid == containerGuid);
        }

        if (articleGuid is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.ArticleGuid == articleGuid);
        }

        if (correlationGuid is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.CorrelationGuid == correlationGuid);
        }

        if (eventType is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.StockEventType == eventType);
        }

        if (actorGuid is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.ActorGuid == actorGuid);
        }

        if (periodStart is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.OccurredAt >= periodStart);
        }

        if (periodEnd is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.OccurredAt <= periodEnd);
        }

        var totalCount = await queryFiltered.CountAsync(cancellationToken);

        var events = await queryFiltered
            .ApplySort(sort, SortFields, DefaultSort, e => e.StockEffect == StockEffect.Decrease ? 0 : 1)
            .ThenBy(e => e.Guid)
            .WithPagination(pagination)
            .ToListAsync(cancellationToken);

        return new PagedResult<StockEventDto>(
            [.. events.Select(e => e.ToDto())],
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }
}

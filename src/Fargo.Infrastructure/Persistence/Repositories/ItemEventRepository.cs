using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Containers;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class ItemEventRepository(FargoDbContext context) : IItemEventRepository, IItemEventQueryRepository
{
    private static readonly Sort DefaultSort = new("occurredat", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<ItemEvent, object?>>> SortFields =
        new Dictionary<string, Expression<Func<ItemEvent, object?>>>
        {
            ["occurredat"] = e => e.OccurredAt,
            ["itemeventtype"] = e => e.ItemEventType,
            ["itemguid"] = e => e.ItemGuid,
        };

    public void Add(ItemEvent itemEvent) => context.ItemEvents.Add(itemEvent);

    public async Task<PagedResult<ItemEventDto>> GetManyInfoAsync(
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
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = context.ItemEvents
            .AsNoTracking()
            .WherePartitionAccessible(
                childOfAnyOfThesePartitions,
                e => e.Item.Partitions,
                partition => partition.PartitionGuid);

        if (itemGuid is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.ItemGuid == itemGuid);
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
            queryFiltered = queryFiltered.Where(e => e.ItemEventType == eventType);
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

        return new PagedResult<ItemEventDto>(
            [.. events.Select(e => e.ToDto())],
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }
}

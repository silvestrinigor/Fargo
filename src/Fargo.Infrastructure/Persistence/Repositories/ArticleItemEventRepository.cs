using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Audits;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class ArticleItemEventRepository(FargoDbContext context) : IArticleItemEventRepository, IArticleItemEventQueryRepository
{
    public void Add(ArticleItemEvent itemEvent)
    {
        context.ArticleItemEvents.Add(itemEvent);
    }

    private static readonly Sort DefaultSort = new("occurredat", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<ArticleItemEvent, object?>>> ArticleItemEventSortFields =
        new Dictionary<string, Expression<Func<ArticleItemEvent, object?>>>
        {
            ["occurredat"] = e => e.OccurredAt,
            ["articleitemeventtype"] = e => e.ArticleItemEventType,
            ["articleguid"] = e => e.ArticleGuid,
        };

    public async Task<PagedResult<ArticleItemEventDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Guid? articleGuid = null,
        ArticleItemEventType? eventType = null,
        Guid? actorGuid = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = ApplyPartitionFilter(
            context.ArticleItemEvents.AsNoTracking(),
            childOfAnyOfThesePartitions);

        if (articleGuid is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.ArticleGuid == articleGuid);
        }

        if (eventType is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.ArticleItemEventType == eventType);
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

        var itemEvents = await queryFiltered
            .ApplySort(sort, ArticleItemEventSortFields, DefaultSort, e => e.Guid)
            .WithPagination(pagination)
            .ToListAsync(cancellationToken);

        // An opening balance says why it exists through the compaction of its article.
        var compactedArticles = itemEvents
            .Where(e => e.ArticleItemEventType == ArticleItemEventType.OpeningBalance)
            .Select(e => e.ArticleGuid)
            .Distinct()
            .ToList();

        var compactions = compactedArticles.Count == 0
            ? []
            : await context.ArticleItemEventCompactions
                .AsNoTracking()
                .Where(c => compactedArticles.Contains(c.ArticleGuid))
                .ToDictionaryAsync(c => c.ArticleGuid, c => c.ToDto(), cancellationToken);

        var items = itemEvents
            .Select(e => e.ToDto(compactions.GetValueOrDefault(e.ArticleGuid)))
            .ToList();

        return new PagedResult<ArticleItemEventDto>(
            items,
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }

    private static IQueryable<ArticleItemEvent> ApplyPartitionFilter(
        IQueryable<ArticleItemEvent> query,
        IReadOnlyCollection<Guid>? partitionGuids)
        => query.WherePartitionAccessible(
            partitionGuids,
            itemEvent => itemEvent.Article.Partitions,
            partition => partition.PartitionGuid);
}

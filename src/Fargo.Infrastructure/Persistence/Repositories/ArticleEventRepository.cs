using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class ArticleEventRepository(FargoDbContext context) : IArticleEventRepository, IArticleEventQueryRepository
{
    private static readonly Sort DefaultSort = new("occurredat", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<ArticleEvent, object?>>> SortFields =
        new Dictionary<string, Expression<Func<ArticleEvent, object?>>>
        {
            ["occurredat"] = e => e.OccurredAt,
            ["articleeventtype"] = e => e.ArticleEventType,
            ["articleguid"] = e => e.ArticleGuid,
        };

    public void Add(ArticleEvent articleEvent) => context.ArticleEvents.Add(articleEvent);

    public async Task<PagedResult<ArticleEventDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Guid? articleGuid = null,
        ArticleEventType? eventType = null,
        Guid? actorGuid = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = context.ArticleEvents
            .AsNoTracking()
            .WherePartitionAccessible(
                childOfAnyOfThesePartitions,
                e => e.Article.Partitions,
                partition => partition.PartitionGuid);

        if (articleGuid is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.ArticleGuid == articleGuid);
        }

        if (eventType is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.ArticleEventType == eventType);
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
            .ApplySort(sort, SortFields, DefaultSort, e => e.Guid)
            .WithPagination(pagination)
            .ToListAsync(cancellationToken);

        return new PagedResult<ArticleEventDto>(
            [.. events.Select(e => e.ToDto())],
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }
}

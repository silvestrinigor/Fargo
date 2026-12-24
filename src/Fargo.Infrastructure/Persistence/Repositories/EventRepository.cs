using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Events;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

/// <summary>
/// Lists the events of every kind as one ordered, paged timeline. Each kind is a query of its own, filtered by the
/// same access rule as that kind's list, projected to the columns the kinds share, and the queries are combined with
/// a single <c>UNION ALL</c> so ordering, counting and paging happen in the database.
/// </summary>
public sealed class EventRepository(FargoDbContext context) : IEventQueryRepository
{
    private static readonly Sort DefaultSort = new("occurredat", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<Row, object?>>> SortFields =
        new Dictionary<string, Expression<Func<Row, object?>>>
        {
            ["occurredat"] = row => row.OccurredAt,
            ["kind"] = row => row.Kind,
        };

    public async Task<PagedResult<EventSummaryDto>> GetManyInfoAsync(
        IReadOnlySet<EventType> kinds,
        IReadOnlyCollection<Guid> partitionAccess,
        Pagination pagination,
        int? eventType = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Guid? entityGuid = null,
        Guid? correlationGuid = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default)
    {
        var accessible = partitionAccess as Guid[] ?? [.. partitionAccess];

        IQueryable<Row>? combined = null;

        foreach (var kind in kinds.Order())
        {
            var rows = InPeriod(
                RowsOf(kind, accessible, eventType, entityGuid, correlationGuid), periodStart, periodEnd);

            combined = combined is null ? rows : combined.Concat(rows);
        }

        if (combined is null)
        {
            return new PagedResult<EventSummaryDto>(
                [], 0, pagination.Page.Value, pagination.Limit.Value, sort ?? DefaultSort);
        }

        var totalCount = await combined.CountAsync(cancellationToken);

        var events = await combined
            .ApplySort(sort, SortFields, DefaultSort, row => row.Guid)
            .WithPagination(pagination)
            .Select(row => new EventSummaryDto(
                row.Guid,
                row.Kind,
                row.EventType,
                row.EntityGuid,
                row.ArticleGuid,
                row.ActorGuid,
                row.OccurredAt,
                row.CorrelationGuid))
            .ToListAsync(cancellationToken);

        return new PagedResult<EventSummaryDto>(
            events,
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }

    private static IQueryable<Row> InPeriod(IQueryable<Row> rows, DateTimeOffset? start, DateTimeOffset? end)
    {
        if (start is not null)
        {
            rows = rows.Where(row => row.OccurredAt >= start);
        }

        if (end is not null)
        {
            rows = rows.Where(row => row.OccurredAt <= end);
        }

        return rows;
    }

    private IQueryable<Row> RowsOf(
        EventType kind, Guid[] accessible, int? eventType, Guid? entityGuid, Guid? correlationGuid)
        => kind switch
        {
            EventType.Article => ArticleRows(accessible, eventType, entityGuid),
            EventType.Container => ItemRows(accessible, eventType, entityGuid, correlationGuid),
            EventType.Stock => StockRows(accessible, eventType, entityGuid, correlationGuid),
            EventType.Partition => PartitionRows(accessible, eventType, entityGuid),
            EventType.User => UserRows(accessible, eventType, entityGuid),
            EventType.UserGroup => UserGroupRows(accessible, eventType, entityGuid),
            EventType.ServiceAccount => ServiceAccountRows(accessible, eventType, entityGuid),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "This kind has no event source."),
        };

    private IQueryable<Row> ArticleRows(Guid[] accessible, int? eventType, Guid? entityGuid)
    {
        var query = context.ArticleEvents
            .AsNoTracking()
            .WherePartitionAccessible(accessible, e => e.Article.Partitions, p => p.PartitionGuid);

        if (entityGuid is not null)
        {
            query = query.Where(e => e.ArticleGuid == entityGuid);
        }

        if (eventType is not null)
        {
            query = query.Where(e => (int)e.ArticleEventType == eventType);
        }

        return query.Select(e => new Row
        {
            Guid = e.Guid,
            Kind = EventType.Article,
            EventType = (int)e.ArticleEventType,
            EntityGuid = e.ArticleGuid,
            ArticleGuid = null,
            ActorGuid = e.ActorGuid,
            OccurredAt = e.OccurredAt,
            CorrelationGuid = null,
        });
    }

    private IQueryable<Row> ItemRows(Guid[] accessible, int? eventType, Guid? entityGuid, Guid? correlationGuid)
    {
        var query = context.ItemEvents
            .AsNoTracking()
            .WherePartitionAccessible(accessible, e => e.Item.Partitions, p => p.PartitionGuid);

        if (entityGuid is not null)
        {
            query = query.Where(e => e.ItemGuid == entityGuid);
        }

        if (correlationGuid is not null)
        {
            query = query.Where(e => e.CorrelationGuid == correlationGuid);
        }

        if (eventType is not null)
        {
            query = query.Where(e => (int)e.ItemEventType == eventType);
        }

        return query.Select(e => new Row
        {
            Guid = e.Guid,
            Kind = EventType.Container,
            EventType = (int)e.ItemEventType,
            EntityGuid = e.ItemGuid,
            ArticleGuid = null,
            ActorGuid = e.ActorGuid,
            OccurredAt = e.OccurredAt,
            CorrelationGuid = e.CorrelationGuid,
        });
    }

    private IQueryable<Row> StockRows(Guid[] accessible, int? eventType, Guid? entityGuid, Guid? correlationGuid)
    {
        var query = context.StockEvents
            .AsNoTracking()
            .WherePartitionAccessible(accessible, e => e.Container.Partitions, p => p.PartitionGuid);

        // A stock event names both a container and an article, so the entity filter matches either.
        if (entityGuid is not null)
        {
            query = query.Where(e => e.ContainerGuid == entityGuid || e.ArticleGuid == entityGuid);
        }

        if (correlationGuid is not null)
        {
            query = query.Where(e => e.CorrelationGuid == correlationGuid);
        }

        if (eventType is not null)
        {
            query = query.Where(e => (int)e.StockEventType == eventType);
        }

        return query.Select(e => new Row
        {
            Guid = e.Guid,
            Kind = EventType.Stock,
            EventType = (int)e.StockEventType,
            EntityGuid = e.ContainerGuid,
            ArticleGuid = e.ArticleGuid,
            ActorGuid = e.ActorGuid,
            OccurredAt = e.OccurredAt,
            CorrelationGuid = e.CorrelationGuid,
        });
    }

    private IQueryable<Row> PartitionRows(Guid[] accessible, int? eventType, Guid? entityGuid)
    {
        // Seeing the events of a partition needs access to that partition.
        var query = context.PartitionEvents
            .AsNoTracking()
            .Where(e => accessible.Contains(e.PartitionGuid));

        if (entityGuid is not null)
        {
            query = query.Where(e => e.PartitionGuid == entityGuid);
        }

        if (eventType is not null)
        {
            query = query.Where(e => (int)e.PartitionEventType == eventType);
        }

        return query.Select(e => new Row
        {
            Guid = e.Guid,
            Kind = EventType.Partition,
            EventType = (int)e.PartitionEventType,
            EntityGuid = e.PartitionGuid,
            ArticleGuid = null,
            ActorGuid = e.ActorGuid,
            OccurredAt = e.OccurredAt,
            CorrelationGuid = null,
        });
    }

    private IQueryable<Row> UserRows(Guid[] accessible, int? eventType, Guid? entityGuid)
    {
        var query = context.UserEvents
            .AsNoTracking()
            .WherePartitionAccessible(accessible, e => e.TargetActor.Partitions, p => p.PartitionGuid);

        if (entityGuid is not null)
        {
            query = query.Where(e => e.UserGuid == entityGuid);
        }

        if (eventType is not null)
        {
            query = query.Where(e => (int)e.UserEventType == eventType);
        }

        return query.Select(e => new Row
        {
            Guid = e.Guid,
            Kind = EventType.User,
            EventType = (int)e.UserEventType,
            EntityGuid = e.UserGuid,
            ArticleGuid = null,
            ActorGuid = e.ActorGuid,
            OccurredAt = e.OccurredAt,
            CorrelationGuid = null,
        });
    }

    private IQueryable<Row> UserGroupRows(Guid[] accessible, int? eventType, Guid? entityGuid)
    {
        var query = context.UserGroupEvents
            .AsNoTracking()
            .WherePartitionAccessible(accessible, e => e.UserGroup.Partitions, p => p.PartitionGuid);

        if (entityGuid is not null)
        {
            query = query.Where(e => e.UserGroupGuid == entityGuid);
        }

        if (eventType is not null)
        {
            query = query.Where(e => (int)e.UserGroupEventType == eventType);
        }

        return query.Select(e => new Row
        {
            Guid = e.Guid,
            Kind = EventType.UserGroup,
            EventType = (int)e.UserGroupEventType,
            EntityGuid = e.UserGroupGuid,
            ArticleGuid = null,
            ActorGuid = e.ActorGuid,
            OccurredAt = e.OccurredAt,
            CorrelationGuid = null,
        });
    }

    private IQueryable<Row> ServiceAccountRows(Guid[] accessible, int? eventType, Guid? entityGuid)
    {
        var query = context.ServiceAccountEvents
            .AsNoTracking()
            .WherePartitionAccessible(accessible, e => e.TargetActor.Partitions, p => p.PartitionGuid);

        if (entityGuid is not null)
        {
            query = query.Where(e => e.ServiceAccountGuid == entityGuid);
        }

        if (eventType is not null)
        {
            query = query.Where(e => (int)e.ServiceAccountEventType == eventType);
        }

        return query.Select(e => new Row
        {
            Guid = e.Guid,
            Kind = EventType.ServiceAccount,
            EventType = (int)e.ServiceAccountEventType,
            EntityGuid = e.ServiceAccountGuid,
            ArticleGuid = null,
            ActorGuid = e.ActorGuid,
            OccurredAt = e.OccurredAt,
            CorrelationGuid = null,
        });
    }

    // The columns the kinds have in common, projected before the UNION ALL.
    private sealed class Row
    {
        public Guid Guid { get; init; }

        public EventType Kind { get; init; }

        public int EventType { get; init; }

        public Guid EntityGuid { get; init; }

        public Guid? ArticleGuid { get; init; }

        public Guid ActorGuid { get; init; }

        public DateTimeOffset OccurredAt { get; init; }

        public Guid? CorrelationGuid { get; init; }
    }
}

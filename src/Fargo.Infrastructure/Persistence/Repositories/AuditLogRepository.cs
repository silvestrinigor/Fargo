using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Audits;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Audits;
using Fargo.Core.Audits;
using Fargo.Core.Entities.Actors;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class AuditLogRepository(FargoDbContext context) : IAuditLogRepository, IAuditLogQueryRepository
{
    public void Add(AuditLog auditLog)
    {
        context.AuditLogs.Add(auditLog);
    }

    public async Task<AuditLogDto?> GetInfoByGuidAsync(
        Guid auditLogGuid,
        AuditLogAccessScope accessScope,
        CancellationToken cancellationToken = default)
    {
        var auditLog = await ApplyAccessScope(context, context.AuditLogs.AsNoTracking(), accessScope)
            .Where(a => a.Guid == auditLogGuid)
            .SingleOrDefaultAsync(cancellationToken);

        return auditLog?.ToDto();
    }

    private static readonly Sort DefaultSort = new("occurredat", SortDirection.Descending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<AuditLog, object?>>> AuditLogSortFields =
        new Dictionary<string, Expression<Func<AuditLog, object?>>>
        {
            ["occurredat"] = a => a.OccurredAt,
            ["actorguid"] = a => a.ActorGuid,
            ["auditlogtype"] = a => a.AuditLogType,
        };

    public async Task<PagedResult<AuditLogDto>> GetManyInfoAsync(
        Pagination pagination,
        AuditLogAccessScope accessScope,
        Guid? actorGuid = null,
        ActorType? actorType = null,
        AuditLogType? auditLogType = null,
        AuditSourceType? sourceType = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = ApplyAccessScope(context, context.AuditLogs.AsNoTracking(), accessScope);

        if (actorGuid is not null)
        {
            queryFiltered = queryFiltered.Where(a => a.ActorGuid == actorGuid);
        }

        if (actorType is not null)
        {
            // The type of the actor is not stored on the audit log; it comes from the actor.
            queryFiltered = queryFiltered.Where(a =>
                context.Actors.Any(actor => actor.Guid == a.ActorGuid && actor.ActorType == actorType));
        }

        if (auditLogType is not null)
        {
            queryFiltered = queryFiltered.Where(a => a.AuditLogType == auditLogType);
        }

        if (sourceType is not null)
        {
            queryFiltered = queryFiltered.Where(a => a.SourceType == sourceType);
        }

        if (periodStart is not null)
        {
            queryFiltered = queryFiltered.Where(a => a.OccurredAt >= periodStart);
        }

        if (periodEnd is not null)
        {
            queryFiltered = queryFiltered.Where(a => a.OccurredAt <= periodEnd);
        }

        var totalCount = await queryFiltered.CountAsync(cancellationToken);

        var auditLogs = await queryFiltered
            .ApplySort(sort, AuditLogSortFields, DefaultSort, a => a.Guid)
            .WithPagination(pagination)
            .ToListAsync(cancellationToken);

        var items = auditLogs.Select(a => a.ToDto()).ToList();

        return new PagedResult<AuditLogDto>(
            items,
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }

    // Restricts the query to audits of actors the reader can access. A reader
    // with global-partition access sees everything. Otherwise an audit is visible
    // when it was recorded by the reader itself, or by an actor that belongs to
    // one of the reader's accessible partitions. The accessible actors are
    // expressed as a subquery over the actors/actor_partitions so the whole
    // filter stays a single translated SQL statement (no actor set round-trip).
    private static IQueryable<AuditLog> ApplyAccessScope(
        FargoDbContext context,
        IQueryable<AuditLog> query,
        AuditLogAccessScope accessScope)
    {
        if (accessScope.HasGlobalAccess)
        {
            return query;
        }

        var selfActorGuid = accessScope.SelfActorGuid;
        var accessiblePartitionGuids = accessScope.AccessiblePartitionGuids;

        var accessibleActorGuids = context.Actors
            .Where(actor =>
                actor.Guid == selfActorGuid
                || actor.Partitions.Any(p => accessiblePartitionGuids.Contains(p.PartitionGuid)))
            .Select(actor => actor.Guid);

        return query.Where(a => accessibleActorGuids.Contains(a.ActorGuid));
    }
}

using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.ServiceAccounts;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class ServiceAccountEventRepository(FargoDbContext context) : IServiceAccountEventRepository, IServiceAccountEventQueryRepository
{
    private static readonly Sort DefaultSort = new("occurredat", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<ServiceAccountEvent, object?>>> SortFields =
        new Dictionary<string, Expression<Func<ServiceAccountEvent, object?>>>
        {
            ["occurredat"] = e => e.OccurredAt,
            ["serviceaccounteventtype"] = e => e.ServiceAccountEventType,
            ["serviceaccountguid"] = e => e.ServiceAccountGuid,
        };

    public void Add(ServiceAccountEvent serviceAccountEvent) => context.ServiceAccountEvents.Add(serviceAccountEvent);

    public async Task<PagedResult<ServiceAccountEventDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Guid? serviceAccountGuid = null,
        ServiceAccountEventType? eventType = null,
        Guid? actorGuid = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = context.ServiceAccountEvents
            .AsNoTracking()
            .WherePartitionAccessible(
                childOfAnyOfThesePartitions,
                e => e.TargetActor.Partitions,
                partition => partition.PartitionGuid);

        if (serviceAccountGuid is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.ServiceAccountGuid == serviceAccountGuid);
        }

        if (eventType is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.ServiceAccountEventType == eventType);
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

        return new PagedResult<ServiceAccountEventDto>(
            [.. events.Select(e => e.ToDto())],
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }
}

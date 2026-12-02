using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Containers;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class ContainerEventRepository(FargoDbContext context) : IContainerEventRepository, IContainerEventQueryRepository
{
    private static readonly Sort DefaultSort = new("occurredat", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<ContainerEvent, object?>>> SortFields =
        new Dictionary<string, Expression<Func<ContainerEvent, object?>>>
        {
            ["occurredat"] = e => e.OccurredAt,
            ["containereventtype"] = e => e.ContainerEventType,
            ["containerguid"] = e => e.ContainerGuid,
        };

    public void Add(ContainerEvent containerEvent) => context.ContainerEvents.Add(containerEvent);

    public async Task<PagedResult<ContainerEventDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Guid? containerGuid = null,
        ContainerEventType? eventType = null,
        Guid? actorGuid = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = context.ContainerEvents
            .AsNoTracking()
            .WherePartitionAccessible(
                childOfAnyOfThesePartitions,
                e => e.Container.Partitions,
                partition => partition.PartitionGuid);

        if (containerGuid is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.ContainerGuid == containerGuid);
        }

        if (eventType is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.ContainerEventType == eventType);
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

        return new PagedResult<ContainerEventDto>(
            [.. events.Select(e => e.ToDto())],
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }
}
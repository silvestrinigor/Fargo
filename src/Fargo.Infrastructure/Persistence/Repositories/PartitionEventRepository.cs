using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Partitions;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class PartitionEventRepository(FargoDbContext context) : IPartitionEventRepository, IPartitionEventQueryRepository
{
    private static readonly Sort DefaultSort = new("occurredat", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<PartitionEvent, object?>>> SortFields =
        new Dictionary<string, Expression<Func<PartitionEvent, object?>>>
        {
            ["occurredat"] = e => e.OccurredAt,
            ["partitioneventtype"] = e => e.PartitionEventType,
            ["partitionguid"] = e => e.PartitionGuid,
        };

    public void Add(PartitionEvent partitionEvent) => context.PartitionEvents.Add(partitionEvent);

    public async Task<PagedResult<PartitionEventDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Guid? partitionGuid = null,
        PartitionEventType? eventType = null,
        Guid? actorGuid = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = context.PartitionEvents.AsNoTracking();

        // Seeing the events of a partition needs access to that partition.
        if (childOfAnyOfThesePartitions is not null)
        {
            var accessible = childOfAnyOfThesePartitions.ToArray();

            queryFiltered = queryFiltered.Where(e => accessible.Contains(e.PartitionGuid));
        }

        if (partitionGuid is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.PartitionGuid == partitionGuid);
        }

        if (eventType is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.PartitionEventType == eventType);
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

        return new PagedResult<PartitionEventDto>(
            [.. events.Select(e => e.ToDto())],
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }
}

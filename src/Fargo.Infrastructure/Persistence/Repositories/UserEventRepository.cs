using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Users;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class UserEventRepository(FargoDbContext context) : IUserEventRepository, IUserEventQueryRepository
{
    private static readonly Sort DefaultSort = new("occurredat", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<UserEvent, object?>>> SortFields =
        new Dictionary<string, Expression<Func<UserEvent, object?>>>
        {
            ["occurredat"] = e => e.OccurredAt,
            ["usereventtype"] = e => e.UserEventType,
            ["userguid"] = e => e.UserGuid,
        };

    public void Add(UserEvent userEvent) => context.UserEvents.Add(userEvent);

    public async Task<PagedResult<UserEventDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Guid? userGuid = null,
        UserEventType? eventType = null,
        Guid? actorGuid = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = context.UserEvents
            .AsNoTracking()
            .WherePartitionAccessible(
                childOfAnyOfThesePartitions,
                e => e.TargetActor.Partitions,
                partition => partition.PartitionGuid);

        if (userGuid is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.UserGuid == userGuid);
        }

        if (eventType is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.UserEventType == eventType);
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

        return new PagedResult<UserEventDto>(
            [.. events.Select(e => e.ToDto())],
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }
}

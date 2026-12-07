using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.UserGroups;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class UserGroupEventRepository(FargoDbContext context) : IUserGroupEventRepository, IUserGroupEventQueryRepository
{
    private static readonly Sort DefaultSort = new("occurredat", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<UserGroupEvent, object?>>> SortFields =
        new Dictionary<string, Expression<Func<UserGroupEvent, object?>>>
        {
            ["occurredat"] = e => e.OccurredAt,
            ["usergroupeventtype"] = e => e.UserGroupEventType,
            ["usergroupguid"] = e => e.UserGroupGuid,
        };

    public void Add(UserGroupEvent userGroupEvent) => context.UserGroupEvents.Add(userGroupEvent);

    public async Task<PagedResult<UserGroupEventDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Guid? userGroupGuid = null,
        UserGroupEventType? eventType = null,
        Guid? actorGuid = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = context.UserGroupEvents
            .AsNoTracking()
            .WherePartitionAccessible(
                childOfAnyOfThesePartitions,
                e => e.UserGroup.Partitions,
                partition => partition.PartitionGuid);

        if (userGroupGuid is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.UserGroupGuid == userGroupGuid);
        }

        if (eventType is not null)
        {
            queryFiltered = queryFiltered.Where(e => e.UserGroupEventType == eventType);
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

        return new PagedResult<UserGroupEventDto>(
            [.. events.Select(e => e.ToDto())],
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }
}

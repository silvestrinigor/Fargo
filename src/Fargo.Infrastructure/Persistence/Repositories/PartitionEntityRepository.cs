using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Partitions;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Items;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

/// <summary>
/// Lists the entities of every kind placed in a partition as one ordered, paged sequence. Each kind is a query of its
/// own, filtered with the same partition and search rules as that kind's list, and the queries are combined with a
/// single <c>UNION ALL</c> so that ordering, counting and paging happen in the database.
/// </summary>
public sealed class PartitionEntityRepository(FargoDbContext context) : IPartitionEntityQueryRepository
{
    private static readonly Sort DefaultSort = new("name", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<Row, object?>>> SortFields =
        new Dictionary<string, Expression<Func<Row, object?>>>
        {
            ["name"] = row => row.SortName,
            ["type"] = row => row.EntityType,
        };

    public async Task<PagedResult<PartitionEntityDto>> GetManyInfoAsync(
        Guid partitionGuid,
        IReadOnlySet<EntityType> types,
        IReadOnlySet<ActorType> actorTypes,
        Pagination pagination,
        Sort? sort = null,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyCollection<Guid> partitionGuids = [partitionGuid];

        IQueryable<Row>? combined = null;

        foreach (var type in types.Order())
        {
            foreach (var rows in await RowsOfAsync(type, actorTypes, partitionGuids, search, cancellationToken))
            {
                combined = combined is null ? rows : combined.Concat(rows);
            }
        }

        if (combined is null)
        {
            return new PagedResult<PartitionEntityDto>(
                [], 0, pagination.Page.Value, pagination.Limit.Value, sort ?? DefaultSort);
        }

        var totalCount = await combined.CountAsync(cancellationToken);

        var entities = await combined
            .ApplySort(sort, SortFields, DefaultSort, row => row.Guid)
            .WithPagination(pagination)
            .Select(row => new PartitionEntityDto(row.Guid, row.EntityType))
            .ToListAsync(cancellationToken);

        return new PagedResult<PartitionEntityDto>(
            entities,
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }

    // One query per source: users and service accounts are both actors, so an actor lists as two sources.
    private async Task<IReadOnlyList<IQueryable<Row>>> RowsOfAsync(
        EntityType type,
        IReadOnlySet<ActorType> actorTypes,
        IReadOnlyCollection<Guid> partitionGuids,
        string? search,
        CancellationToken cancellationToken)
    {
        switch (type)
        {
            case EntityType.Article:
                return
                [
                    ArticleRepository
                        .ApplySearch(ArticleRepository.ApplyPartitionFilter(context.Articles.AsNoTracking(), partitionGuids), search)
                        .Select(article => new Row
                        {
                            Guid = article.Guid,
                            EntityType = EntityType.Article,
                            SortName = (string)article.Name
                        })
                ];

            case EntityType.Item:
                {
                    // Same rule as the item list without a status: only active items, none inside a lost container.
                    var insideLost = await ItemRepository.AllGuidsInsideAnyLostContainerAsync(context, cancellationToken);

                    return
                    [
                        ItemRepository
                        .ApplySearch(ItemRepository.ApplyPartitionFilter(context.Items.AsNoTracking(), partitionGuids), search)
                        .Where(item => item.Status == ItemStatus.Active && !insideLost.Contains(item.Guid))
                        .Select(item => new Row
                        {
                            Guid = item.Guid,
                            EntityType = EntityType.Item,
                            SortName = (string)item.Article.Name
                        })
                    ];
                }

            case EntityType.Actor:
                return ActorRows(actorTypes, partitionGuids, search);

            case EntityType.UserGroup:
                return
                [
                    UserGroupRepository
                        .ApplySearch(UserGroupRepository.ApplyPartitionFilter(context.UserGroups.AsNoTracking(), partitionGuids), search)
                        .Select(group => new Row
                        {
                            Guid = group.Guid,
                            EntityType = EntityType.UserGroup,
                            SortName = (string)group.Nameid
                        })
                ];

            case EntityType.SupplyOrder:
                return
                [
                    SupplyOrderRepository
                        .ApplySearch(SupplyOrderRepository.ApplyPartitionFilter(context.SupplyOrders.AsNoTracking(), partitionGuids), search)
                        .Select(order => new Row
                        {
                            Guid = order.Guid,
                            EntityType = EntityType.SupplyOrder,
                            SortName = (string)order.Reference
                        })
                ];

            default:
                throw new ArgumentOutOfRangeException(nameof(type), type, "This kind is not placed in a partition.");
        }
    }

    private List<IQueryable<Row>> ActorRows(
        IReadOnlySet<ActorType> actorTypes,
        IReadOnlyCollection<Guid> partitionGuids,
        string? search)
    {
        List<IQueryable<Row>> sources = [];

        if (actorTypes.Contains(ActorType.User))
        {
            sources.Add(UserRepository
                .ApplySearch(UserRepository.ApplyPartitionFilter(context.Users.AsNoTracking(), partitionGuids), search)
                .Select(user => new Row
                {
                    Guid = user.ActorGuid,
                    EntityType = EntityType.Actor,
                    SortName = (string)user.Actor.Nameid
                }));
        }

        if (actorTypes.Contains(ActorType.Service))
        {
            var accounts = ServiceAccountRepository
                .ApplyPartitionFilter(context.ServiceAccounts.AsNoTracking(), partitionGuids);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var pattern = $"%{SearchPattern.Escape(search.Trim())}%";

                accounts = accounts.Where(account =>
                    EF.Functions.ILike((string)account.Actor.Nameid, pattern, SearchPattern.EscapeChar));
            }

            sources.Add(accounts.Select(account => new Row
            {
                Guid = account.ActorGuid,
                EntityType = EntityType.Actor,
                SortName = (string)account.Actor.Nameid
            }));
        }

        return sources;
    }
    // The columns the kinds have in common. SortName is used to order and is never returned.
    private sealed class Row
    {
        public Guid Guid { get; init; }

        public EntityType EntityType { get; init; }

        public string SortName { get; init; } = string.Empty;
    }
}

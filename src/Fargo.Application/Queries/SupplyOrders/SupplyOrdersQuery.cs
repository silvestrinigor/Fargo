using Fargo.Application.Abstractions;
using Fargo.Application.Common;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.SupplyOrders;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.SupplyOrders;

namespace Fargo.Application.Queries.SupplyOrders;

/// <summary>
/// The text search is case-insensitive over the reference and description, or matches a full GUID.
/// </summary>
public sealed record SupplyOrdersQuery(
    Pagination WithPagination,
    SupplyOrderStatus? Status = null,
    IReadOnlyCollection<Guid>? ChildOfAnyOfThesePartitions = null,
    Sort? Sort = null,
    string? Search = null,
    IReadOnlyCollection<Guid>? Guids = null
) : IQuery<PagedResult<SupplyOrderSummaryDto>>;

public sealed class SupplyOrdersQueryHandler(
    IActorRepository actorRepository,
    ISupplyOrderQueryRepository supplyOrderRepository,
    ICurrentActor currentActor
) : IQueryHandler<SupplyOrdersQuery, PagedResult<SupplyOrderSummaryDto>>
{
    public async Task<PagedResult<SupplyOrderSummaryDto>> HandleAsync(
        SupplyOrdersQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadSupplyOrders);

        var partitionGuids = PartitionQueryFilter.ForPartitionedEntities(
            actor.PartitionAccessGuids,
            query.ChildOfAnyOfThesePartitions);

        return await supplyOrderRepository.GetManyInfoAsync(
            query.WithPagination,
            partitionGuids,
            query.Status,
            query.Sort,
            query.Search,
            query.Guids,
            cancellationToken);
    }
}

using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.SupplyOrders;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.SupplyOrders;

public sealed record SupplyOrderSingleQuery(Guid SupplyOrderGuid) : IQuery<SupplyOrderDto?>;

public sealed class SupplyOrderSingleQueryHandler(
    IActorRepository actorRepository,
    ISupplyOrderQueryRepository supplyOrderRepository,
    ICurrentActor currentActor
) : IQueryHandler<SupplyOrderSingleQuery, SupplyOrderDto?>
{
    public async Task<SupplyOrderDto?> HandleAsync(
        SupplyOrderSingleQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadSupplyOrders);

        return await supplyOrderRepository.GetInfoByGuidAsync(
            query.SupplyOrderGuid,
            actor.PartitionAccessGuids,
            cancellationToken);
    }
}

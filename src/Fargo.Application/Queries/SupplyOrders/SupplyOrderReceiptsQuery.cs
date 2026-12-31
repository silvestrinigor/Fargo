using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.SupplyOrders;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.SupplyOrders;

public sealed record SupplyOrderReceiptsQuery(Guid SupplyOrderGuid)
    : IQuery<IReadOnlyCollection<SupplyOrderReceiptDto>?>;

public sealed class SupplyOrderReceiptsQueryHandler(
    IActorRepository actorRepository,
    ISupplyOrderQueryRepository supplyOrderRepository,
    ICurrentActor currentActor
) : IQueryHandler<SupplyOrderReceiptsQuery, IReadOnlyCollection<SupplyOrderReceiptDto>?>
{
    public async Task<IReadOnlyCollection<SupplyOrderReceiptDto>?> HandleAsync(
        SupplyOrderReceiptsQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadSupplyOrders);

        return await supplyOrderRepository.GetReceiptsAsync(
            query.SupplyOrderGuid,
            actor.PartitionAccessGuids,
            cancellationToken);
    }
}

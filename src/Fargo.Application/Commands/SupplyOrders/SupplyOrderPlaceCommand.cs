using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.SupplyOrders;

namespace Fargo.Application.Commands.SupplyOrders;

public sealed record SupplyOrderPlaceCommand(Guid SupplyOrderGuid) : ICommand;

public sealed class SupplyOrderPlaceCommandHandler(
    IActorRepository actorRepository,
    ISupplyOrderRepository supplyOrderRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<SupplyOrderPlaceCommand>
{
    public async Task HandleAsync(SupplyOrderPlaceCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.PlaceSupplyOrder);

        var order = await supplyOrderRepository.GetByGuidAsync(command.SupplyOrderGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(order, command.SupplyOrderGuid);

        actor.ThrowIfWriteAccessDenied(order);

        order.Place(timeProvider.GetUtcNow());
    }
}

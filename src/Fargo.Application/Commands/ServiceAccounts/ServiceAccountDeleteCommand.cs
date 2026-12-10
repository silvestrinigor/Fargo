using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.ServiceAccounts;

namespace Fargo.Application.Commands.ServiceAccounts;

public sealed record ServiceAccountDeleteCommand(
    Guid ServiceAccountGuid
) : ICommand;

public sealed class ServiceAccountDeleteCommandHandler(
    IActorRepository actorRepository,
    IServiceAccountRepository serviceAccountRepository,
    ICurrentActor currentActor
) : ICommandHandler<ServiceAccountDeleteCommand>
{
    public async Task HandleAsync(ServiceAccountDeleteCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.DeleteServiceAccount);

        var account = await serviceAccountRepository.GetByGuidAsync(command.ServiceAccountGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(account, command.ServiceAccountGuid, EntityType.Actor);

        serviceAccountRepository.Remove(account);
    }
}

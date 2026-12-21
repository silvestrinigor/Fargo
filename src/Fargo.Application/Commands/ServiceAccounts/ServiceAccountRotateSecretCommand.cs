using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.ServiceAccounts;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.ServiceAccounts;
using Fargo.Core.Events;
using Fargo.Core.Identity.Credentials;

namespace Fargo.Application.Commands.ServiceAccounts;

/// <summary>Returns the new one-time secret.</summary>
public sealed record ServiceAccountRotateSecretCommand(
    Guid ServiceAccountGuid
) : ICommand<ServiceAccountCreatedDto>;

public sealed class ServiceAccountRotateSecretCommandHandler(
    IActorRepository actorRepository,
    IServiceAccountRepository serviceAccountRepository,
    IClientSecretGenerator secretGenerator,
    IPasswordHasher passwordHasher,
    ICurrentActor currentActor,
    IServiceAccountEventRepository serviceAccountEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<ServiceAccountRotateSecretCommand, ServiceAccountCreatedDto>
{
    public async Task<ServiceAccountCreatedDto> HandleAsync(ServiceAccountRotateSecretCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.RotateServiceAccountSecret);

        var account = await serviceAccountRepository.GetByGuidAsync(command.ServiceAccountGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(account, command.ServiceAccountGuid, EntityType.Actor);

        actor.ThrowIfWriteAccessDenied(account.Actor);

        var secret = secretGenerator.Generate();

        account.RotateSecret(passwordHasher.Hash(secret));

        serviceAccountEventRepository.Add(ServiceAccountEvent.NewSecretRotatedEvent(account.Actor, timeProvider.GetUtcNow(), actor.Guid));

        return new ServiceAccountCreatedDto(account.ActorGuid, account.Actor.Nameid.ToString(), secret.Value);
    }
}

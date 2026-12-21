using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos;
using Fargo.Core.Common;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Users;

public sealed record UserSetPasswordExpirationCommand(Guid UserGuid, PasswordExpirationDto Expiration) : ICommand;

/// <remarks>
/// Sets how long the user's password stays valid by default. It applies the next time the password
/// is changed; a zero period means the password must be changed immediately.
/// </remarks>
public sealed class UserSetPasswordExpirationCommandHandler(
    IActorRepository actorRepository,
    IUserRepository userRepository,
    ICurrentActor currentActor,
    IUserEventRepository userEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<UserSetPasswordExpirationCommand>
{
    public async Task HandleAsync(
        UserSetPasswordExpirationCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ChangeAnotherUserPassword);

        if (command.Expiration.ExpirationPeriod < TimeSpan.Zero)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.UserPasswordExpirationNegative,
                "The password expiration period cannot be negative.",
                FargoErrorType.InvalidOperation);
        }

        var user = await userRepository.GetByGuidAsync(command.UserGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(user, command.UserGuid, EntityType.Actor);

        actor.ThrowIfWriteAccessDenied(user.Actor);

        user.Authentication.DefaultPasswordExpirationPeriod = command.Expiration.ExpirationPeriod;

        userEventRepository.Add(UserEvent.NewPasswordExpirationChangedEvent(user.Actor, timeProvider.GetUtcNow(), actor.Guid));
    }
}

public sealed record UserRemovePasswordExpirationCommand(Guid UserGuid) : ICommand;

/// <remarks>
/// Passwords of the user no longer expire by default. Leaves the user as it is when no period is set.
/// </remarks>
public sealed class UserRemovePasswordExpirationCommandHandler(
    IActorRepository actorRepository,
    IUserRepository userRepository,
    ICurrentActor currentActor,
    IUserEventRepository userEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<UserRemovePasswordExpirationCommand>
{
    public async Task HandleAsync(
        UserRemovePasswordExpirationCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ChangeAnotherUserPassword);

        var user = await userRepository.GetByGuidAsync(command.UserGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(user, command.UserGuid, EntityType.Actor);

        actor.ThrowIfWriteAccessDenied(user.Actor);

        if (user.Authentication.DefaultPasswordExpirationPeriod is null)
        {
            return;
        }

        user.Authentication.DefaultPasswordExpirationPeriod = null;

        userEventRepository.Add(UserEvent.NewPasswordExpirationChangedEvent(user.Actor, timeProvider.GetUtcNow(), actor.Guid));
    }
}

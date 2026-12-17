using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;

namespace Fargo.Application.Decorators;

/// <summary>
/// Rejects a command marked <see cref="ISystemOnlyCommand"/> unless the caller is the built-in System actor. Added
/// by the registration layer only for such commands.
/// </summary>
internal static class SystemOnlyCommandHandlerDecorator
{
    public static void EnsureSystem(ICurrentActor? currentActor)
    {
        if (currentActor is null)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.ActorNotSystem,
                "This operation can only be performed by the built-in System actor.",
                FargoErrorType.NotAuthorized);
        }

        currentActor.ThrowIfNotSystemActor();
    }
}

public sealed class SystemOnlyCommandHandlerDecorator<TCommand>(
    ICommandHandler<TCommand> inner,
    ICurrentActor? currentActor) : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public Task HandleAsync(TCommand command, CancellationToken cancellationToken = default)
    {
        SystemOnlyCommandHandlerDecorator.EnsureSystem(currentActor);

        return inner.HandleAsync(command, cancellationToken);
    }
}

public sealed class SystemOnlyCommandHandlerDecorator<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner,
    ICurrentActor? currentActor) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public Task<TResponse> HandleAsync(TCommand command, CancellationToken cancellationToken = default)
    {
        SystemOnlyCommandHandlerDecorator.EnsureSystem(currentActor);

        return inner.HandleAsync(command, cancellationToken);
    }
}

using Fargo.Application.Abstractions;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Decorators;
using Fargo.Application.Tests.Common;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using NSubstitute;

namespace Fargo.Application.Tests.Decorators;

public class SystemOnlyCommandHandlerDecoratorTests
{
    public sealed record SampleCommand : ICommand, ISystemOnlyCommand;

    private readonly ICommandHandler<SampleCommand> inner = Substitute.For<ICommandHandler<SampleCommand>>();

    private static TestCurrentActor System()
        => new() { Guid = FargoCoreWellKnowGuids.SystemActorGuid, ActorType = ActorType.System };

    [Fact]
    public async Task WhenSystemActor_RunsTheInnerHandler()
    {
        var decorator = new SystemOnlyCommandHandlerDecorator<SampleCommand>(inner, System());

        await decorator.HandleAsync(new SampleCommand());

        await inner.Received(1).HandleAsync(Arg.Any<SampleCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task WhenNotSystemActor_ThrowsAndDoesNotRunInner()
    {
        var user = new TestCurrentActor { Guid = Guid.NewGuid(), ActorType = ActorType.User };
        var decorator = new SystemOnlyCommandHandlerDecorator<SampleCommand>(inner, user);

        var exception = await Assert.ThrowsAsync<FargoApplicationException>(() => decorator.HandleAsync(new SampleCommand()));

        Assert.Equal(FargoErrorCodes.ActorNotSystem, exception.Code);
        await inner.DidNotReceive().HandleAsync(Arg.Any<SampleCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task WhenNoCurrentActor_Throws()
    {
        var decorator = new SystemOnlyCommandHandlerDecorator<SampleCommand>(inner, currentActor: null);

        await Assert.ThrowsAsync<FargoApplicationException>(() => decorator.HandleAsync(new SampleCommand()));

        await inner.DidNotReceive().HandleAsync(Arg.Any<SampleCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task WhenServiceActorUsesTheSystemGuid_StillThrows()
    {
        // The guard checks both the type and the guid, so a non-System type is rejected even with the System guid.
        var impostor = new TestCurrentActor { Guid = FargoCoreWellKnowGuids.SystemActorGuid, ActorType = ActorType.Service };
        var decorator = new SystemOnlyCommandHandlerDecorator<SampleCommand>(inner, impostor);

        await Assert.ThrowsAsync<FargoApplicationException>(() => decorator.HandleAsync(new SampleCommand()));
    }
}

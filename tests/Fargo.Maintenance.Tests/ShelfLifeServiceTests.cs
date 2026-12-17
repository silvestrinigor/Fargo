using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Maintenance.Options;
using Fargo.Maintenance.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Fargo.Maintenance.Tests;

public class ShelfLifeServiceTests
{
    private readonly ICommandHandler<ItemExpireBatchCommand, int> expire =
        Substitute.For<ICommandHandler<ItemExpireBatchCommand, int>>();

    private readonly ShelfLifeOptions settings = new() { BatchSize = 100 };

    private ShelfLifeService CreateService()
    {
        var services = new ServiceCollection();

        services.AddSingleton(expire);

        return new ShelfLifeService(
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            Microsoft.Extensions.Options.Options.Create(settings),
            new FakeTimeProvider(),
            NullLogger<ShelfLifeService>.Instance);
    }

    [Fact]
    public async Task ShouldKeepGoing_WhileTheBatchesAreFull()
    {
        expire.HandleAsync(Arg.Any<ItemExpireBatchCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(100), Task.FromResult(100), Task.FromResult(3));

        await CreateService().RunOnceAsync(settings, CancellationToken.None);

        await expire.Received(3).HandleAsync(
            Arg.Is<ItemExpireBatchCommand>(c => c != null && c.BatchSize == 100), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ShouldStop_AtTheFirstShortBatch()
    {
        expire.HandleAsync(Arg.Any<ItemExpireBatchCommand>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(0));

        await CreateService().RunOnceAsync(settings, CancellationToken.None);

        await expire.Received(1).HandleAsync(Arg.Any<ItemExpireBatchCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ShouldSwallowAFailure_ToTryAgainAtTheNextInterval()
    {
        expire.HandleAsync(Arg.Any<ItemExpireBatchCommand>(), Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new InvalidOperationException("database down"));

        await CreateService().RunOnceAsync(settings, CancellationToken.None);

        await expire.Received(1).HandleAsync(Arg.Any<ItemExpireBatchCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ShouldNotSwallowACancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        expire.HandleAsync(Arg.Any<ItemExpireBatchCommand>(), Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new OperationCanceledException(cancellation.Token));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateService().RunOnceAsync(settings, cancellation.Token));
    }
}

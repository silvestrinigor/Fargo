using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Maintenance.Options;
using Fargo.Maintenance.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Fargo.Maintenance.Tests;

public class ContainerMetricsServiceTests
{
    private readonly ICommandHandler<RecalculateContainerMetricsCommand, int> recalculate =
        Substitute.For<ICommandHandler<RecalculateContainerMetricsCommand, int>>();

    private readonly ICommandHandler<ReconcileContainerMetricsCommand, int> reconcile =
        Substitute.For<ICommandHandler<ReconcileContainerMetricsCommand, int>>();

    private readonly ContainerMetricsOptions settings = new() { BatchSize = 100 };

    private ContainerMetricsService CreateService()
    {
        var services = new ServiceCollection();

        services.AddSingleton(recalculate);

        services.AddSingleton(reconcile);

        return new ContainerMetricsService(
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            Microsoft.Extensions.Options.Options.Create(settings),
            new FakeTimeProvider(),
            NullLogger<ContainerMetricsService>.Instance);
    }

    [Fact]
    public async Task Recalculating_ShouldKeepGoing_WhileTheBatchesAreFull()
    {
        recalculate.HandleAsync(Arg.Any<RecalculateContainerMetricsCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(100), Task.FromResult(100), Task.FromResult(7));

        await CreateService().RecalculateOnceAsync(settings, CancellationToken.None);

        await recalculate.Received(3).HandleAsync(
            Arg.Is<RecalculateContainerMetricsCommand>(c => c != null && c.BatchSize == 100), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Recalculating_ShouldStop_AtTheFirstShortBatch()
    {
        recalculate.HandleAsync(Arg.Any<RecalculateContainerMetricsCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(0));

        await CreateService().RecalculateOnceAsync(settings, CancellationToken.None);

        await recalculate.Received(1).HandleAsync(Arg.Any<RecalculateContainerMetricsCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Recalculating_ShouldSwallowAFailure_ToTryAgainAtTheNextInterval()
    {
        recalculate.HandleAsync(Arg.Any<RecalculateContainerMetricsCommand>(), Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new InvalidOperationException("database down"));

        await CreateService().RecalculateOnceAsync(settings, CancellationToken.None);

        await recalculate.Received(1).HandleAsync(Arg.Any<RecalculateContainerMetricsCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Recalculating_ShouldNotSwallowACancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        recalculate.HandleAsync(Arg.Any<RecalculateContainerMetricsCommand>(), Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new OperationCanceledException(cancellation.Token));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateService().RecalculateOnceAsync(settings, cancellation.Token));
    }

    [Fact]
    public async Task Reconciling_ShouldRunTheCommandWithTheBatchSize()
    {
        reconcile.HandleAsync(Arg.Any<ReconcileContainerMetricsCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(42));

        await CreateService().ReconcileOnceAsync(settings, CancellationToken.None);

        await reconcile.Received(1).HandleAsync(
            Arg.Is<ReconcileContainerMetricsCommand>(c => c != null && c.BatchSize == 100), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reconciling_ShouldSwallowAFailure()
    {
        reconcile.HandleAsync(Arg.Any<ReconcileContainerMetricsCommand>(), Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new InvalidOperationException("database down"));

        await CreateService().ReconcileOnceAsync(settings, CancellationToken.None);
    }
}

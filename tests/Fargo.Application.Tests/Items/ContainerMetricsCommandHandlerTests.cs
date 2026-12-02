using Fargo.Application.Commands.Items;
using Fargo.Application.Persistence.Repositories;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Fargo.Application.Tests.Items;

public class ContainerMetricsCommandHandlerTests
{
    private readonly IContainerMetricsRepository repository = Substitute.For<IContainerMetricsRepository>();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Recalculating_TakesTheMarkedContainers_AndRecalculatesThem()
    {
        Guid[] marked = [Guid.NewGuid(), Guid.NewGuid()];
        repository.TakeMarkedContainersAsync(50, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>(marked));

        var count = await new RecalculateContainerMetricsCommandHandler(repository, clock)
            .HandleAsync(new RecalculateContainerMetricsCommand(50));

        Assert.Equal(2, count);
        await repository.Received(1).RecalculateAsync(marked, clock.GetUtcNow(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Recalculating_WithNothingMarked_DoesNothing()
    {
        repository.TakeMarkedContainersAsync(50, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([]));

        var count = await new RecalculateContainerMetricsCommandHandler(repository, clock)
            .HandleAsync(new RecalculateContainerMetricsCommand(50));

        Assert.Equal(0, count);
        await repository.DidNotReceiveWithAnyArgs().RecalculateAsync(default!, default);
    }

    [Fact]
    public async Task Recalculating_RejectsABatchSizeThatIsNotPositive()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => new RecalculateContainerMetricsCommandHandler(repository, clock)
                .HandleAsync(new RecalculateContainerMetricsCommand(0)));
    }

    [Fact]
    public async Task Reconciling_WalksEveryContainerInBatches_ByTheLastGuidOfEachBatch()
    {
        Guid[] first = [Guid.NewGuid(), Guid.NewGuid()];
        Guid[] second = [Guid.NewGuid()];
        repository.GetContainerGuidsAfterAsync(null, 2, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>(first));
        repository.GetContainerGuidsAfterAsync(first[1], 2, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>(second));
        repository.GetContainerGuidsAfterAsync(second[0], 2, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([]));

        var count = await new ReconcileContainerMetricsCommandHandler(repository, clock)
            .HandleAsync(new ReconcileContainerMetricsCommand(2));

        Assert.Equal(3, count);
        await repository.Received(1).RecalculateAsync(first, clock.GetUtcNow(), Arg.Any<CancellationToken>());
        await repository.Received(1).RecalculateAsync(second, clock.GetUtcNow(), Arg.Any<CancellationToken>());
    }
}

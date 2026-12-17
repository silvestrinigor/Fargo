using Fargo.Application.Commands.Retention;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Common;
using Fargo.Core.Events;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Fargo.Application.Tests.Retention;

public class CompactArticleStockCommandHandlerTests
{
    private readonly IItemStockHistoryRepository stockHistory = Substitute.For<IItemStockHistoryRepository>();
    private readonly IStockEventRepository stockEventRepository = Substitute.For<IStockEventRepository>();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero));

    private static readonly Guid ArticleGuid = Guid.Parse("a1000000-0000-4000-8000-000000000001");
    private static readonly Guid ContainerA = Guid.Parse("c1000000-0000-4000-8000-00000000000a");
    private static readonly Guid ContainerB = Guid.Parse("c1000000-0000-4000-8000-00000000000b");
    private static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    private DateTimeOffset Cutoff => clock.GetUtcNow() - Retention;

    private CompactArticleStockCommandHandler CreateHandler()
        => new(stockHistory, stockEventRepository, clock, NullLogger<CompactArticleStockCommandHandler>.Instance);

    private void Deletes(long count, params ContainerNet[] nets)
        => stockHistory.DeleteStockEventsBeforeAsync(ArticleGuid, Cutoff, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new CompactedStock(count, nets)));

    [Fact]
    public async Task ShouldTakeTheExclusiveLockBeforeReadingOrDeleting()
    {
        Deletes(0);

        await CreateHandler().HandleAsync(new CompactArticleStockCommand(ArticleGuid, Cutoff, Retention));

        Received.InOrder(() =>
        {
            stockHistory.AcquireArticleStockLockAsync(ArticleGuid, true, Arg.Any<CancellationToken>());

            stockHistory.GetCompactionAsync(ArticleGuid, Arg.Any<CancellationToken>());

            stockHistory.DeleteStockEventsBeforeAsync(ArticleGuid, Cutoff, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task ShouldWriteOneOpeningBalancePerContainerAndRecordTheCompaction()
    {
        // A: created 10, moved 4 to B. B: received 4, deleted 1. Nets: A 6, B 3.
        Deletes(3, new ContainerNet(ContainerA, 6), new ContainerNet(ContainerB, 3));

        var result = await CreateHandler().HandleAsync(new CompactArticleStockCommand(ArticleGuid, Cutoff, Retention));

        Assert.Equal(3, result.CompactedEventCount);
        Assert.Equal(2, result.OpeningBalanceCount);
        Assert.False(result.Skipped);

        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.StockEventType == StockEventType.StockOpeningBalance
            && e.ContainerGuid == ContainerA
            && e.StockEffect == StockEffect.Increase
            && e.Quantity.Amount == 6
            && e.OccurredAt == Cutoff
            && e.ActorGuid == FargoCoreWellKnowGuids.SystemActorGuid));
        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null && e.ContainerGuid == ContainerB && e.Quantity.Amount == 3));

        stockHistory.Received(1).AddCompaction(Arg.Is<ArticleStockCompaction>(c => c != null &&
            c.ArticleGuid == ArticleGuid
            && c.CompactedThrough == Cutoff
            && c.CompactedEventCount == 3
            && c.RetentionPeriod == Retention
            && c.PerformedAt == clock.GetUtcNow()));
    }

    [Fact]
    public async Task ALaterRun_ShouldUpdateTheExistingCompaction()
    {
        var earlier = ArticleStockCompaction.New(ArticleGuid, Cutoff.AddDays(-1), 5, Retention, Cutoff);
        stockHistory.GetCompactionAsync(ArticleGuid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ArticleStockCompaction?>(earlier));
        Deletes(2, new ContainerNet(ContainerA, 1));

        await CreateHandler().HandleAsync(new CompactArticleStockCommand(ArticleGuid, Cutoff, Retention));

        Assert.Equal(Cutoff, earlier.CompactedThrough);
        Assert.Equal(7, earlier.CompactedEventCount);
        stockHistory.DidNotReceive().AddCompaction(Arg.Any<ArticleStockCompaction>());
    }

    [Fact]
    public async Task ACutoffAtOrBeforeTheHorizon_ShouldChangeNothing()
    {
        var current = ArticleStockCompaction.New(ArticleGuid, Cutoff, 5, Retention, Cutoff);
        stockHistory.GetCompactionAsync(ArticleGuid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ArticleStockCompaction?>(current));

        var result = await CreateHandler().HandleAsync(new CompactArticleStockCommand(ArticleGuid, Cutoff, Retention));

        Assert.True(result.Skipped);
        await stockHistory.DidNotReceiveWithAnyArgs().DeleteStockEventsBeforeAsync(default, default);

        stockEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task ANegativeNet_ShouldLeaveTheContainer()
    {
        Deletes(1, new ContainerNet(ContainerA, -2));

        await CreateHandler().HandleAsync(new CompactArticleStockCommand(ArticleGuid, Cutoff, Retention));

        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.ContainerGuid == ContainerA && e.StockEffect == StockEffect.Decrease && e.Quantity.Amount == 2));
    }
}

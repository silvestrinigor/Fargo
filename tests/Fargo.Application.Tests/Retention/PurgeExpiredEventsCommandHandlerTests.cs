using Fargo.Application.Commands.Retention;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Events;
using Fargo.Core.Settings;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Fargo.Application.Tests.Retention;

public class PurgeExpiredEventsCommandHandlerTests
{
    private readonly ISettingRepository settingRepository = Substitute.For<ISettingRepository>();
    private readonly IRetentionRepository retentionRepository = Substitute.For<IRetentionRepository>();
    private readonly IItemStockHistoryRepository stockHistory = Substitute.For<IItemStockHistoryRepository>();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero));

    private PurgeExpiredEventsCommandHandler CreateHandler()
        => new(settingRepository, retentionRepository, stockHistory, clock, NullLogger<PurgeExpiredEventsCommandHandler>.Instance);

    private void Settings(params Setting[] settings)
        => settingRepository.GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Setting>>(settings));

    private Setting StockRetention(int days)
        => Setting.New(SettingKey.StockEventRetention, null, TimeSpan.FromDays(days), clock.GetUtcNow(), Guid.Empty);

    [Fact]
    public async Task WithoutRetention_ShouldDeleteNothing()
    {
        Settings();

        var run = await CreateHandler().HandleAsync(new PurgeExpiredEventsCommand(100));

        Assert.Equal(0, run.DeletedCount);
        Assert.Null(run.StockCutoff);
        Assert.Empty(run.ArticlesToCompact);
        await retentionRepository.DidNotReceiveWithAnyArgs().DeleteEventsBeforeAsync(default, default, default);
    }

    [Fact]
    public async Task OnlyStockEventsAreDeleted_NotOtherKinds()
    {
        Settings(StockRetention(30));

        await CreateHandler().HandleAsync(new PurgeExpiredEventsCommand(100));

        var now = clock.GetUtcNow();
        await retentionRepository.Received(1).DeleteEventsBeforeAsync(EventType.Stock, now.AddDays(-30), 100, Arg.Any<CancellationToken>());

        // No other kind of event is purged on a schedule any more.
        await retentionRepository.DidNotReceive().DeleteEventsBeforeAsync(EventType.User, Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        await retentionRepository.DidNotReceive().DeleteEventsBeforeAsync(EventType.Article, Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FullBatches_ShouldBeRepeatedUntilAShortOne()
    {
        Settings(StockRetention(30));
        retentionRepository.DeleteEventsBeforeAsync(EventType.Stock, Arg.Any<DateTimeOffset>(), 10, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(10), Task.FromResult(10), Task.FromResult(3));

        var run = await CreateHandler().HandleAsync(new PurgeExpiredEventsCommand(10));

        Assert.Equal(23, run.DeletedCount);
        await retentionRepository.Received(3).DeleteEventsBeforeAsync(EventType.Stock, Arg.Any<DateTimeOffset>(), 10, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StockRetention_ShouldListTheArticlesToCompactWithTheCutoff()
    {
        Settings(StockRetention(30));
        var article = Guid.NewGuid();
        var cutoff = clock.GetUtcNow().AddDays(-30);
        stockHistory.GetArticlesToCompactAsync(cutoff, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>([article]));

        var run = await CreateHandler().HandleAsync(new PurgeExpiredEventsCommand(100));

        Assert.Equal(cutoff, run.StockCutoff);
        Assert.Equal(TimeSpan.FromDays(30), run.StockRetention);
        Assert.Equal([article], run.ArticlesToCompact);
    }
}

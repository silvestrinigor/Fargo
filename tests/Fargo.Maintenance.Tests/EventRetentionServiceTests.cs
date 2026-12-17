using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Retention;
using Fargo.Application.Dtos.Retention;
using Fargo.Application.Persistence.Repositories;
using Fargo.Maintenance.Options;
using Fargo.Maintenance.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Fargo.Maintenance.Tests;

public class EventRetentionServiceTests
{
    private readonly IRetentionRepository retention = Substitute.For<IRetentionRepository>();

    private readonly ICommandHandler<PurgeExpiredEventsCommand, EventRetentionRunDto> purge =
        Substitute.For<ICommandHandler<PurgeExpiredEventsCommand, EventRetentionRunDto>>();

    private readonly ICommandHandler<CompactArticleStockCommand, ArticleStockCompactionDto> compact =
        Substitute.For<ICommandHandler<CompactArticleStockCommand, ArticleStockCompactionDto>>();

    private readonly IAsyncDisposable jobLock = Substitute.For<IAsyncDisposable>();

    private readonly EventRetentionOptions settings = new() { BatchSize = 250 };

    private static readonly DateTimeOffset Cutoff = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public EventRetentionServiceTests()
    {
        retention.TryAcquireJobLockAsync(RetentionJob.Events, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IAsyncDisposable?>(jobLock));
    }

    private EventRetentionService CreateService()
    {
        var services = new ServiceCollection();

        services.AddSingleton(retention);

        services.AddSingleton(purge);

        services.AddSingleton(compact);

        return new EventRetentionService(
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            Microsoft.Extensions.Options.Options.Create(settings),
            new FakeTimeProvider(),
            NullLogger<EventRetentionService>.Instance);
    }

    private void Plan(params Guid[] articles)
        => purge.HandleAsync(Arg.Any<PurgeExpiredEventsCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new EventRetentionRunDto(0, Cutoff, TimeSpan.FromDays(30), articles)));

    [Fact]
    public async Task WhenAnotherInstanceHoldsTheLock_ShouldDoNothing()
    {
        retention.TryAcquireJobLockAsync(RetentionJob.Events, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IAsyncDisposable?>(null));

        await CreateService().RunOnceAsync(settings, CancellationToken.None);

        await purge.DidNotReceiveWithAnyArgs().HandleAsync(default!);
    }

    [Fact]
    public async Task ShouldPurgeThenCompactEachArticleAndReleaseTheLock()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        Plan(first, second);

        await CreateService().RunOnceAsync(settings, CancellationToken.None);

        await purge.Received(1).HandleAsync(Arg.Is<PurgeExpiredEventsCommand>(c => c != null && c.BatchSize == 250), Arg.Any<CancellationToken>());
        await compact.Received(1).HandleAsync(
            Arg.Is<CompactArticleStockCommand>(c => c != null && c.ArticleGuid == first && c.Cutoff == Cutoff && c.Retention == TimeSpan.FromDays(30)),
            Arg.Any<CancellationToken>());

        await compact.Received(1).HandleAsync(Arg.Is<CompactArticleStockCommand>(c => c != null && c.ArticleGuid == second), Arg.Any<CancellationToken>());

        await jobLock.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task AFailedArticle_ShouldNotStopTheOthers()
    {
        var failing = Guid.NewGuid();
        var next = Guid.NewGuid();
        Plan(failing, next);
        compact.HandleAsync(Arg.Is<CompactArticleStockCommand>(c => c != null && c.ArticleGuid == failing), Arg.Any<CancellationToken>())
            .Returns<Task<ArticleStockCompactionDto>>(_ => throw new InvalidOperationException("article deleted"));

        await CreateService().RunOnceAsync(settings, CancellationToken.None);

        await compact.Received(1).HandleAsync(Arg.Is<CompactArticleStockCommand>(c => c != null && c.ArticleGuid == next), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task WithoutItemRetention_ShouldCompactNothing()
    {
        purge.HandleAsync(Arg.Any<PurgeExpiredEventsCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new EventRetentionRunDto(5, null, null, [])));

        await CreateService().RunOnceAsync(settings, CancellationToken.None);

        await compact.DidNotReceiveWithAnyArgs().HandleAsync(default!);
    }

    [Fact]
    public async Task ShouldSwallowFailuresButRethrowCancellation()
    {
        purge.HandleAsync(Arg.Any<PurgeExpiredEventsCommand>(), Arg.Any<CancellationToken>())
            .Returns<Task<EventRetentionRunDto>>(_ => throw new InvalidOperationException("database down"));

        await CreateService().RunOnceAsync(settings, CancellationToken.None);

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        purge.HandleAsync(Arg.Any<PurgeExpiredEventsCommand>(), Arg.Any<CancellationToken>())
            .Returns<Task<EventRetentionRunDto>>(_ => throw new OperationCanceledException(cancellation.Token));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateService().RunOnceAsync(settings, cancellation.Token));
    }
}

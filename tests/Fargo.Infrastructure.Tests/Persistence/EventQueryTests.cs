using Fargo.Application.Common.Paging;
using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The cross-kind events timeline: article and partition events listed together, ordered and paged in the database
/// across the per-kind tables. The tests place their entities in the global partition and list it.
/// </summary>
public class EventQueryTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private static readonly Pagination Everything = new(new Page(1), new Limit(Limit.MaxValue));

    private static readonly Guid Actor = Guid.Parse("7a1c0000-0000-4000-8000-0000000000e1");

    private static readonly IReadOnlySet<EventType> ArticleAndPartition =
        new HashSet<EventType> { EventType.Article, EventType.Partition };

    public async Task InitializeAsync()
    {
        await using var context = postgres.CreateContext();

        if (!await context.Partitions.AnyAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid))
        {
            context.Partitions.Add(Partition.CreateGlobalPartition(new Name("global")));

            await context.SaveChangesAsync();
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ShouldListEventsOfSeveralKindsNewestFirst()
    {
        var seeded = await SeedAsync();

        var page = await ListAsync(ArticleAndPartition, sort: new Sort("occurredat", SortDirection.Descending));

        var mine = page.Items.Where(e => e.Guid == seeded.ArticleEvent || e.Guid == seeded.PartitionEvent).ToList();

        Assert.Equal([seeded.PartitionEvent, seeded.ArticleEvent], mine.Select(e => e.Guid));
        Assert.Equal(EventType.Partition, mine[0].Kind);
        Assert.Equal(EventType.Article, mine[1].Kind);
    }

    [Fact]
    public async Task ShouldKeepOnlyTheRequestedKinds()
    {
        var seeded = await SeedAsync();

        var page = await ListAsync(new HashSet<EventType> { EventType.Article });

        Assert.Contains(page.Items, e => e.Guid == seeded.ArticleEvent);
        Assert.DoesNotContain(page.Items, e => e.Guid == seeded.PartitionEvent);
    }

    [Fact]
    public async Task ShouldFilterByTheEntityItHappenedTo()
    {
        var seeded = await SeedAsync();

        var page = await ListAsync(ArticleAndPartition, entityGuid: seeded.Article);

        var single = Assert.Single(page.Items);
        Assert.Equal(seeded.ArticleEvent, single.Guid);
        Assert.Equal(seeded.Article, single.EntityGuid);
    }

    [Fact]
    public async Task ShouldFilterByPeriod()
    {
        var seeded = await SeedAsync();

        // Only the partition event, which is one minute after the article event.
        var page = await ListAsync(ArticleAndPartition, periodStart: seeded.Instant.AddSeconds(30));

        Assert.Contains(page.Items, e => e.Guid == seeded.PartitionEvent);
        Assert.DoesNotContain(page.Items, e => e.Guid == seeded.ArticleEvent);
    }

    [Fact]
    public async Task ShouldFilterBySingleKindEventType()
    {
        var seeded = await SeedAsync();

        var page = await ListAsync(
            new HashSet<EventType> { EventType.Article }, eventType: (int)ArticleEventType.Edited);

        Assert.Contains(page.Items, e => e.Guid == seeded.ArticleEditEvent);
        Assert.DoesNotContain(page.Items, e => e.Guid == seeded.ArticleEvent);
    }

    [Fact]
    public async Task ShouldListNothingWhenTheActorCanAccessNoPartition()
    {
        await SeedAsync();

        await using var context = postgres.CreateContext();

        var page = await new EventRepository(context).GetManyInfoAsync(
            ArticleAndPartition, [], Everything);

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }

    private async Task<PagedResult<Application.Dtos.Events.EventSummaryDto>> ListAsync(
        IReadOnlySet<EventType> kinds,
        int? eventType = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Guid? entityGuid = null,
        Sort? sort = null)
    {
        await using var context = postgres.CreateContext();

        return await new EventRepository(context).GetManyInfoAsync(
            kinds,
            [FargoCoreWellKnowGuids.GlobalPartitionGuid],
            Everything,
            eventType,
            periodStart,
            periodEnd,
            entityGuid,
            correlationGuid: null,
            sort);
    }

    private async Task<Seeded> SeedAsync()
    {
        var instant = new DateTimeOffset(2026, 3, 1, 9, 0, 0, TimeSpan.Zero).AddSeconds(Random.Shared.Next(100_000));
        var article = Article.NewArticle(new Name($"Widget {Guid.NewGuid()}"));

        await using var context = postgres.CreateContext();

        var global = await context.Partitions.SingleAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid);

        article.AddPartition(global);
        context.Articles.Add(article);

        var articleCreated = ArticleEvent.NewCreatedEvent(article, instant, Actor);
        var articleEdited = ArticleEvent.NewEditedEvent(article, ["name"], instant.AddSeconds(10), Actor);
        var partitionCreated = PartitionEvent.NewCreatedEvent(global, instant.AddMinutes(1), Actor);

        context.ArticleEvents.AddRange(articleCreated, articleEdited);
        context.PartitionEvents.Add(partitionCreated);

        await context.SaveChangesAsync();

        return new Seeded(
            instant, article.Guid, articleCreated.Guid, articleEdited.Guid, partitionCreated.Guid);
    }

    private sealed record Seeded(
        DateTimeOffset Instant, Guid Article, Guid ArticleEvent, Guid ArticleEditEvent, Guid PartitionEvent);
}

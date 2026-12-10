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
/// Article events belong to their article, and are saved with the change that caused them, so the foreign key, the
/// array column and the cascading delete are checked against PostgreSQL.
/// </summary>
public class ArticleEventPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Actor = Guid.Parse("7a1c0000-0000-4000-8000-0000000000ac");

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
    public async Task TheChangedFieldsOfAnEdit_ShouldRoundTrip()
    {
        await using var context = postgres.CreateContext();
        var article = Article.NewArticle(new Name($"Widget {Guid.NewGuid()}"));
        var created = ArticleEvent.NewCreatedEvent(article, Instant, Actor);
        var edited = ArticleEvent.NewEditedEvent(article, ["name", "mass"], Instant.AddMinutes(1), Actor);
        context.Articles.Add(article);

        context.ArticleEvents.AddRange(created, edited);

        await context.SaveChangesAsync();

        var stored = await context.ArticleEvents.AsNoTracking()
            .Where(e => e.ArticleGuid == article.Guid)
            .OrderBy(e => e.OccurredAt)
            .ToListAsync();

        Assert.Equal([ArticleEventType.Created, ArticleEventType.Edited], stored.Select(e => e.ArticleEventType));
        Assert.Empty(stored[0].ChangedFields);
        Assert.Equal(["name", "mass"], stored[1].ChangedFields);
        Assert.All(stored, e => Assert.Equal(Actor, e.ActorGuid));
    }

    [Fact]
    public async Task DeletingAnArticle_ShouldDeleteItsEventsIncludingTheBaseRows()
    {
        await using var context = postgres.CreateContext();
        var doomed = Article.NewArticle(new Name($"Doomed {Guid.NewGuid()}"));
        var kept = Article.NewArticle(new Name($"Kept {Guid.NewGuid()}"));
        var doomedEvent = ArticleEvent.NewCreatedEvent(doomed, Instant, Actor);
        var keptEvent = ArticleEvent.NewCreatedEvent(kept, Instant, Actor);
        context.Articles.AddRange(doomed, kept);

        context.ArticleEvents.AddRange(doomedEvent, keptEvent);

        await context.SaveChangesAsync();

        // A request loads only the article, so the database deletes the events: when tracked, EF would delete their
        // base rows after the trigger already did.
        context.ChangeTracker.Clear();

        context.Articles.Remove(await context.Articles.SingleAsync(a => a.Guid == doomed.Guid));

        await context.SaveChangesAsync();

        Assert.False(await context.ArticleEvents.AnyAsync(e => e.Guid == doomedEvent.Guid));
        Assert.True(await context.ArticleEvents.AnyAsync(e => e.Guid == keptEvent.Guid));

        var baseRows = await context.Database
            .SqlQuery<int>($"SELECT count(*)::integer AS \"Value\" FROM events WHERE guid = {doomedEvent.Guid}")
            .SingleAsync();
        Assert.Equal(0, baseRows);
    }

    [Fact]
    public async Task TheRepository_ShouldListOnlyEventsOfArticlesInTheGivenPartitions()
    {
        await using var context = postgres.CreateContext();
        var global = Article.NewArticle(new Name($"Global {Guid.NewGuid()}"));
        var otherPartition = Partition.CreatePartition(
            new Name($"Other {Guid.NewGuid()}"),
            await context.Partitions.SingleAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid));
        var scoped = Article.NewArticle(new Name($"Scoped {Guid.NewGuid()}"));
        scoped.AddPartition(otherPartition);

        context.Partitions.Add(otherPartition);

        context.Articles.AddRange(global, scoped);
        context.ArticleEvents.AddRange(
            ArticleEvent.NewCreatedEvent(global, Instant, Actor),
            ArticleEvent.NewCreatedEvent(scoped, Instant, Actor));

        await context.SaveChangesAsync();

        var repository = new ArticleEventRepository(context);

        var page = await repository.GetManyInfoAsync(
            new Fargo.Application.Common.Paging.Pagination(),
            childOfAnyOfThesePartitions: [otherPartition.Guid],
            actorGuid: Actor);

        Assert.Equal(scoped.Guid, Assert.Single(page.Items).ArticleGuid);
    }
}

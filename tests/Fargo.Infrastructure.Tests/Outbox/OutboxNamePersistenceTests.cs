using Fargo.Application.IntegrationEvents;
using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Fargo.Infrastructure.Tests.Outbox;

/// <summary>
/// The names read from the database when the change tracker does not have the entity are checked against PostgreSQL,
/// which translates the queries.
/// </summary>
public class OutboxNamePersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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
    public async Task AnEventOfAnEntityTheContextDoesNotTrack_ShouldBeNamedFromTheDatabase()
    {
        var widget = Article.NewArticle(new Name($"Widget {Guid.NewGuid()}"));
        var box = Article.NewArticleContainer(new Name($"Box {Guid.NewGuid()}"));
        var container = Item.CreateItem(box);
        var item = Item.CreateItem(widget);
        item.PlaceInsideContainer(container);

        await using (var context = postgres.CreateContext())
        {
            context.Articles.AddRange(widget, box);

            context.Items.AddRange(container, item);

            await context.SaveChangesAsync();
        }

        // Nothing is loaded: the event only knows the guids.
        await using (var context = postgres.CreateContext())
        {
            context.ArticleItemEvents.Add(
                ArticleItemEvent.NewContainedItemDeletedEvent(item.Guid, widget.Guid, container.Guid, Instant, Actor));

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();
        var messages = (await read.OutboxMessages.ToListAsync())
            .Select(m => JsonSerializer.Deserialize<IntegrationEventMessage>(m.Body, IntegrationEventJson.Options)!)
            .Where(m => m.EntityGuid == item.Guid || m.EntityGuid == widget.Guid)
            .ToList();

        var itemDeleted = Assert.Single(messages, m => m.EventType == IntegrationEventTypes.ItemDeleted);
        var stockRemoved = Assert.Single(messages, m => m.EventType == "article-item.removed");

        Assert.Equal(widget.Name.Value, itemDeleted.Data![IntegrationEventMessage.NameKey]!.GetValue<string>());
        Assert.Equal(widget.Name.Value, stockRemoved.Data![IntegrationEventMessage.NameKey]!.GetValue<string>());
    }
}

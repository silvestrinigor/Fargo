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

        // Only the item is loaded: its article and its container are not, and the stock event only knows the container guid.
        await using (var context = postgres.CreateContext())
        {
            var loaded = await context.Items.SingleAsync(i => i.Guid == item.Guid);

            context.ItemEvents.Add(ItemEvent.NewItemStockRemovedEvent(loaded, container.Guid, Guid.NewGuid(), Instant, Actor));

            context.Items.Remove(loaded);

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();
        var messages = (await read.OutboxMessages.ToListAsync())
            .Select(m => JsonSerializer.Deserialize<IntegrationEventMessage>(m.Body, IntegrationEventJson.Options)!)
            .Where(m => m.EntityGuid == item.Guid || m.EntityGuid == container.Guid)
            .ToList();

        var itemDeleted = Assert.Single(messages, m => m.EventType == IntegrationEventTypes.ItemDeleted);
        var stockRemoved = Assert.Single(messages, m => m.EventType == "item.stock-removed");

        Assert.Equal(widget.Name.Value, itemDeleted.Data![IntegrationEventMessage.NameKey]!.GetValue<string>());
        Assert.Equal(widget.Guid, itemDeleted.Data!["articleGuid"]!.GetValue<Guid>());
        Assert.Equal(container.Guid, stockRemoved.EntityGuid);
        Assert.Equal(box.Name.Value, stockRemoved.Data![IntegrationEventMessage.NameKey]!.GetValue<string>());
    }
}

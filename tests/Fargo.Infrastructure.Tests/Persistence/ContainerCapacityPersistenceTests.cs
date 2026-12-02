using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Paging;
using Fargo.Application.IntegrationEvents;
using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// Capacity events are recorded with the recalculation of the figures, in one transaction with the outbox message, so
/// they are checked against PostgreSQL.
/// </summary>
public class ContainerCapacityPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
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

    private static Item Shelf(double maxKilograms)
        => Item.CreateItem(Article.NewArticleContainer(new Name($"Shelf {Guid.NewGuid()}"), Mass.FromKilograms(maxKilograms)));

    private static Item Crate() => Item.CreateItem(Article.NewArticleContainer(new Name($"Crate {Guid.NewGuid()}")));

    private static Item Thing(double kilograms)
    {
        var article = Article.NewArticle(new Name($"Thing {Guid.NewGuid()}"));
        article.SetMetrics(Mass.FromKilograms(kilograms), null, null, null);

        return Item.CreateItem(article);
    }

    private async Task SaveAsync(params object[] entities)
    {
        await using var context = postgres.CreateContext();

        context.AddRange(entities);

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Runs the recalculation like the maintenance service does, a transaction per batch, until nothing is marked.
    /// </summary>
    private async Task DrainAsync()
    {
        while (true)
        {
            await using var context = postgres.CreateContext();
            await using var transaction = await context.Database.BeginTransactionAsync();

            var handler = new RecalculateContainerMetricsCommandHandler(
                new ContainerMetricsRepository(context),
                new ItemRepository(context),
                new ContainerEventRepository(context),
                TimeProvider.System);

            var taken = await handler.HandleAsync(new RecalculateContainerMetricsCommand(500));

            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            if (taken == 0)
            {
                return;
            }
        }
    }

    private async Task<List<ContainerEvent>> EventsAsync(Item container)
    {
        await using var context = postgres.CreateContext();

        return await context.ContainerEvents.AsNoTracking()
            .Where(e => e.ContainerGuid == container.Guid)
            .OrderBy(e => e.OccurredAt)
            .ToListAsync();
    }

    private async Task AddToAsync(Item container, params Item[] items)
    {
        await using var context = postgres.CreateContext();

        var parent = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == container.Guid);

        foreach (var item in items)
        {
            item.PlaceInsideContainer(parent);
        }

        context.Items.AddRange(items);

        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task CrossingAThreshold_RecordsOneEvent_WithAnOutboxMessage_AndTheFirstFigureOnlySetsTheBand()
    {
        var shelf = Shelf(10);
        await SaveAsync(shelf);
        await AddToAsync(shelf, Thing(6));

        // The first figure of the container: 60% is where it starts, not a change.
        await DrainAsync();
        Assert.Empty(await EventsAsync(shelf));

        await AddToAsync(shelf, Thing(3));
        await DrainAsync();

        var events = await EventsAsync(shelf);
        var evt = Assert.Single(events);
        Assert.Equal(CapacityBand.Half, evt.PreviousBand);
        Assert.Equal(CapacityBand.Critical, evt.NewBand);
        Assert.Equal(9, evt.UsedMass.Kilograms, 6);
        Assert.Equal(Mass.FromKilograms(10), evt.MaxMass);
        Assert.Equal(FargoCoreWellKnowGuids.SystemActorGuid, evt.ActorGuid);
        Assert.Equal(EventType.Container, evt.EventType);

        await using var context = postgres.CreateContext();
        var message = await context.OutboxMessages.AsNoTracking().SingleAsync(m => m.EventId == evt.Guid);
        var body = JsonSerializer.Deserialize<IntegrationEventMessage>(message.Body, IntegrationEventJson.Options)!;
        Assert.Equal("container.capacity-changed", body.EventType);
        Assert.Equal(shelf.Guid, body.EntityGuid);
        Assert.Equal(FargoCoreWellKnowGuids.SystemActorGuid, body.ActorGuid);
        Assert.Equal("Half", body.Data!["previousBand"]!.GetValue<string>());
        Assert.Equal("Critical", body.Data!["newBand"]!.GetValue<string>());
    }

    [Fact]
    public async Task ChangesInsideTheBand_RecordNothing_AndTheBandIsReportedOnce()
    {
        var shelf = Shelf(10);
        await SaveAsync(shelf);
        await AddToAsync(shelf, Thing(1));
        await DrainAsync();

        await AddToAsync(shelf, Thing(4.5));
        await DrainAsync();
        await AddToAsync(shelf, Thing(0.4));
        await DrainAsync();
        await AddToAsync(shelf, Thing(0.4));
        await DrainAsync();

        // 1 kg is none; 5.5 kg is half; 5.9 and 6.3 kg stay half.
        var evt = Assert.Single(await EventsAsync(shelf));
        Assert.Equal(CapacityBand.None, evt.PreviousBand);
        Assert.Equal(CapacityBand.Half, evt.NewBand);
    }

    [Fact]
    public async Task TheContentsOfANestedContainer_MoveTheBandOfTheContainerThatHoldsIt()
    {
        var shelf = Shelf(10);
        var crate = Crate();
        crate.PlaceInsideContainer(shelf);
        await SaveAsync(shelf, crate);
        await DrainAsync();

        // Nothing is added to the shelf itself: the weight goes into the crate.
        await AddToAsync(crate, Thing(8.5));
        await DrainAsync();

        var evt = Assert.Single(await EventsAsync(shelf));
        Assert.Equal(CapacityBand.None, evt.PreviousBand);
        Assert.Equal(CapacityBand.High, evt.NewBand);
        Assert.Empty(await EventsAsync(crate));
    }

    [Fact]
    public async Task EmptyingAContainer_RecordsTheFallOnlyOnceTwoPointsBelowTheThreshold()
    {
        var shelf = Shelf(10);
        var heavy = Thing(8.5);
        await SaveAsync(shelf);
        await AddToAsync(shelf, heavy, Thing(0.1));
        await DrainAsync();

        // 0.1 kg of the 8.6 kg stay: 8.6 kg is the start (high), then the heavy item leaves.
        await using (var context = postgres.CreateContext())
        {
            context.Items.Remove(await context.Items.SingleAsync(i => i.Guid == heavy.Guid));
            await context.SaveChangesAsync();
        }

        await DrainAsync();

        var evt = Assert.Single(await EventsAsync(shelf));
        Assert.Equal(CapacityBand.High, evt.PreviousBand);
        Assert.Equal(CapacityBand.None, evt.NewBand);
    }

    [Fact]
    public async Task AContainerWithoutAMaximum_RecordsNoEvents()
    {
        var crate = Crate();
        await SaveAsync(crate);
        await DrainAsync();

        await AddToAsync(crate, Thing(500));
        await DrainAsync();

        Assert.Empty(await EventsAsync(crate));
    }

    [Fact]
    public async Task ChangingTheMaximumMass_MarksTheContainers_AndTheirBandIsCheckedAgain()
    {
        var shelf = Shelf(10);
        await SaveAsync(shelf);
        await AddToAsync(shelf, Thing(6));
        await DrainAsync();

        await using (var context = postgres.CreateContext())
        {
            // 6 kg of 6.5 kg is 92%.
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE article_containers SET max_mass_value = 6.5 WHERE article_guid = {shelf.ArticleGuid}");
        }

        await DrainAsync();

        var evt = Assert.Single(await EventsAsync(shelf));
        Assert.Equal(CapacityBand.Half, evt.PreviousBand);
        Assert.Equal(CapacityBand.Critical, evt.NewBand);
        Assert.Equal(Mass.FromKilograms(6.5), evt.MaxMass);
    }

    [Fact]
    public async Task RemovingTheMaximumMass_ForgetsTheBandWithoutAnEvent()
    {
        var shelf = Shelf(10);
        await SaveAsync(shelf);
        await AddToAsync(shelf, Thing(9));
        await DrainAsync();

        await using (var context = postgres.CreateContext())
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE article_containers SET max_mass_value = NULL, max_mass_unit = NULL WHERE article_guid = {shelf.ArticleGuid}");
        }

        await DrainAsync();

        Assert.Empty(await EventsAsync(shelf));

        await using var check = postgres.CreateContext();
        var band = await check.Database
            .SqlQuery<short>($"SELECT last_reported_band AS \"Value\" FROM item_container_metrics WHERE container_guid = {shelf.Guid}")
            .SingleAsync();
        Assert.Equal((short)CapacityBand.None, band);
    }

    [Fact]
    public async Task DeletingTheContainer_DeletesItsEvents_IncludingTheBaseRows()
    {
        var shelf = Shelf(10);
        await SaveAsync(shelf);
        await AddToAsync(shelf, Thing(1));
        await DrainAsync();
        await AddToAsync(shelf, Thing(9));
        await DrainAsync();

        var evt = Assert.Single(await EventsAsync(shelf));

        await using (var context = postgres.CreateContext())
        {
            context.Items.Remove(await context.Items.SingleAsync(i => i.Guid == shelf.Guid));
            await context.SaveChangesAsync();
        }

        Assert.Empty(await EventsAsync(shelf));

        await using var check = postgres.CreateContext();
        Assert.Equal(0, await check.Database
            .SqlQuery<int>($"SELECT COUNT(*)::integer AS \"Value\" FROM events WHERE guid = {evt.Guid}")
            .SingleAsync());
    }

    [Fact]
    public async Task TheQuery_FiltersByContainerType_AndByThePartitionsOfTheItem()
    {
        var shelf = Shelf(10);
        await SaveAsync(shelf);
        await AddToAsync(shelf, Thing(1));
        await DrainAsync();
        await AddToAsync(shelf, Thing(9));
        await DrainAsync();

        await using var context = postgres.CreateContext();
        var repository = new ContainerEventRepository(context);

        var all = await repository.GetManyInfoAsync(new Pagination(), null, shelf.Guid, ContainerEventType.CapacityChanged);
        var hidden = await repository.GetManyInfoAsync(new Pagination(), [Guid.NewGuid()], shelf.Guid);
        var nothing = await repository.GetManyInfoAsync(new Pagination(), [], shelf.Guid);
        var other = await repository.GetManyInfoAsync(new Pagination(), null, Guid.NewGuid());

        var dto = Assert.Single(all.Items);
        Assert.Equal(CapacityBand.None, dto.PreviousBand);
        Assert.Equal(CapacityBand.Reached, dto.NewBand);
        Assert.Equal(0, hidden.TotalCount);
        Assert.Equal(0, nothing.TotalCount);
        Assert.Equal(0, other.TotalCount);
    }

    [Fact]
    public async Task TheQuery_ShowsTheEventsOfAnItemInAPartitionTheCallerCanAccess()
    {
        var shelf = Shelf(10);
        await using (var context = postgres.CreateContext())
        {
            var global = await context.Partitions.SingleAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid);
            shelf.AddPartition(global);
            context.Items.Add(shelf);
            await context.SaveChangesAsync();
        }

        await AddToAsync(shelf, Thing(1));
        await DrainAsync();
        await AddToAsync(shelf, Thing(9));
        await DrainAsync();

        await using var read = postgres.CreateContext();
        var repository = new ContainerEventRepository(read);

        Assert.Equal(1, (await repository.GetManyInfoAsync(
            new Pagination(), [FargoCoreWellKnowGuids.GlobalPartitionGuid], shelf.Guid)).TotalCount);
        Assert.Equal(0, (await repository.GetManyInfoAsync(new Pagination(), [Guid.NewGuid()], shelf.Guid)).TotalCount);

        // The outbox message carries the partitions of the item.
        var message = await read.OutboxMessages.AsNoTracking()
            .Where(m => m.AggregateGuid == shelf.Guid && m.EventType == "container.capacity-changed")
            .SingleAsync();
        var body = JsonSerializer.Deserialize<IntegrationEventMessage>(message.Body, IntegrationEventJson.Options)!;
        Assert.Equal([FargoCoreWellKnowGuids.GlobalPartitionGuid], body.PartitionGuids);
    }
}
using Fargo.Application.Common.Paging;
using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// A partitions changed event belongs to any item, and has no capacity band or mass. It is stored with those columns
/// empty and is deleted with its item.
/// </summary>
public class ItemPartitionsEventPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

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

    private static Item Thing() => Item.CreateItem(Article.NewArticle(new Name($"Thing {Guid.NewGuid()}")));

    private async Task<Item> SaveWithEventAsync()
    {
        var thing = Thing();

        await using var context = postgres.CreateContext();

        context.Items.Add(thing);

        context.ItemEvents.Add(ItemEvent.NewPartitionsChangedEvent(thing, Instant, Guid.NewGuid()));

        await context.SaveChangesAsync();

        return thing;
    }

    [Fact]
    public async Task APartitionsChangedEvent_IsStoredWithoutBandsOrMasses_AndListedByItem()
    {
        var thing = await SaveWithEventAsync();

        await using var context = postgres.CreateContext();

        var stored = await context.ItemEvents.AsNoTracking().SingleAsync(e => e.ItemGuid == thing.Guid);

        Assert.Equal(ItemEventType.PartitionsChanged, stored.ItemEventType);
        Assert.Null(stored.PreviousBand);
        Assert.Null(stored.NewBand);
        Assert.Null(stored.UsedMass);
        Assert.Null(stored.MaxMass);

        var page = await new ItemEventRepository(context).GetManyInfoAsync(
            new Pagination(Page.FirstPage, Limit.MaxLimit), itemGuid: thing.Guid);

        var listed = Assert.Single(page.Items);

        Assert.Equal(thing.Guid, listed.ItemGuid);
        Assert.Equal(ItemEventType.PartitionsChanged, listed.EventType);
        Assert.Null(listed.PreviousBand);
        Assert.Null(listed.UsedMass);
    }

    [Fact]
    public async Task DeletingTheItem_DeletesItsEvents_IncludingTheBaseRows()
    {
        var thing = await SaveWithEventAsync();

        await using var context = postgres.CreateContext();

        var guid = await context.ItemEvents.Where(e => e.ItemGuid == thing.Guid).Select(e => e.Guid).SingleAsync();

        context.Items.Remove(await context.Items.SingleAsync(i => i.Guid == thing.Guid));

        await context.SaveChangesAsync();

        Assert.False(await context.ItemEvents.AnyAsync(e => e.ItemGuid == thing.Guid));
        Assert.False(await context.Set<Event>().AnyAsync(e => e.Guid == guid));
    }
}

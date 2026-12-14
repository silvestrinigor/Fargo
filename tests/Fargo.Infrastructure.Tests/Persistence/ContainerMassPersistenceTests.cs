using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The mass of a container's contents mixes items and the event-tracked stock SQL, so it is checked against PostgreSQL.
/// </summary>
public class ContainerMassPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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

    private static Article WithMass(Article article, double? kilograms)
    {
        if (kilograms is { } kg)
        {
            article.SetMetrics(Mass.FromKilograms(kg), null, null, null);
        }

        return article;
    }

    [Fact]
    public async Task ContentsMass_CountsItemsAndEventStock_DirectOrWithDescendants()
    {
        Item shelf, crate;
        await using (var context = postgres.CreateContext())
        {
            shelf = Item.CreateItem(WithMass(Article.NewArticleContainer(new Name($"Shelf {Guid.NewGuid()}")), 5));
            crate = Item.CreateItem(WithMass(Article.NewArticleContainer(new Name($"Crate {Guid.NewGuid()}")), 1));
            var anvil = Item.CreateItem(WithMass(Article.NewArticle(new Name($"Anvil {Guid.NewGuid()}")), 20));
            var mystery = Item.CreateItem(Article.NewArticle(new Name($"Mystery {Guid.NewGuid()}")));
            var sand = WithMass(Article.NewArticle(new Name($"Sand {Guid.NewGuid()}"), ArticleTrackingMode.Event), 2);

            crate.PlaceInsideContainer(shelf);

            anvil.PlaceInsideContainer(shelf);

            mystery.PlaceInsideContainer(crate);

            context.Articles.Add(sand);

            context.Items.AddRange(shelf, crate, anvil, mystery);

            context.ArticleItemEvents.Add(ArticleItemEvent.NewAddedEvent(sand, crate, Scalar.FromAmount(3), Instant, Actor));

            await context.SaveChangesAsync();
        }

        await using var check = postgres.CreateContext();
        var repository = new ItemRepository(check);

        // Directly on the shelf: the crate (1 kg) and the anvil (20 kg).
        var direct = await repository.GetContentsMassAsync(shelf.Guid, includeDescendants: false);
        Assert.Equal(21, direct.Total.Kilograms, 6);
        Assert.Equal(0, direct.UnknownMassCount);

        // With the crate's contents: 3 units of 2 kg of sand and an item of unknown mass.
        var all = await repository.GetContentsMassAsync(shelf.Guid, includeDescendants: true);
        Assert.Equal(27, all.Total.Kilograms, 6);
        Assert.Equal(1, all.UnknownMassCount);
    }
}

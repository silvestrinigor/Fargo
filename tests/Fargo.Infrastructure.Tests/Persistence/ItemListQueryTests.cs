using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Items;
using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The item list returns the item's own columns and whether it is a container, so its query does not read the
/// partitions; those and the lost-container flag come only from the get-by-guid query.
/// </summary>
public class ItemListQueryTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await using var context = postgres.CreateContext();

        if (!await context.Partitions.AnyAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid))
        {
            context.Partitions.Add(Partition.CreateGlobalPartition(new Fargo.Core.Informations.Name("global")));

            await context.SaveChangesAsync();
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task SummaryProjection_ShouldNotReadThePartitions()
    {
        await using var context = postgres.CreateContext();

        var sql = context.Items.Select(ItemSummaryDtoMappings.Projection).ToQueryString();

        Assert.DoesNotContain("partition", sql, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<(Item Box, Item Inside, Item Loose, Item OtherBox)> SaveTreeAsync()
    {
        var widget = Article.NewArticle(new Name($"Widget {Guid.NewGuid()}"));
        var boxArticle = Article.NewArticleContainer(new Name($"Box {Guid.NewGuid()}"));
        var box = Item.CreateItem(boxArticle);
        var otherBox = Item.CreateItem(boxArticle);
        var inside = Item.CreateItem(widget);
        var loose = Item.CreateItem(widget);
        inside.PlaceInsideContainer(box);

        await using var context = postgres.CreateContext();

        context.AddRange(widget, boxArticle, box, otherBox, inside, loose);

        await context.SaveChangesAsync();

        return (box, inside, loose, otherBox);
    }

    [Fact]
    public async Task GetManyInfo_ShouldFlagContainerItems()
    {
        var (box, inside, _, _) = await SaveTreeAsync();

        await using var context = postgres.CreateContext();

        var page = await new ItemRepository(context).GetManyInfoOrderedByGuidAsync(
            new Pagination(), guids: [box.Guid, inside.Guid]);

        Assert.True(page.Items.Single(i => i.Guid == box.Guid).IsContainer);
        Assert.False(page.Items.Single(i => i.Guid == inside.Guid).IsContainer);
    }

    [Fact]
    public async Task GetManyInfo_WithAParentContainer_ShouldReturnOnlyItsDirectChildren()
    {
        var (box, inside, loose, otherBox) = await SaveTreeAsync();

        await using var context = postgres.CreateContext();

        var page = await new ItemRepository(context).GetManyInfoOrderedByGuidAsync(
            new Pagination(), guids: [box.Guid, inside.Guid, loose.Guid, otherBox.Guid], parentContainer: box.Guid);

        Assert.Equal([inside.Guid], page.Items.Select(i => i.Guid));
        Assert.Equal(1, page.TotalCount);
    }

    [Fact]
    public async Task GetManyInfo_WithRootsOnly_ShouldReturnOnlyItemsInNoContainer()
    {
        var (box, inside, loose, otherBox) = await SaveTreeAsync();

        await using var context = postgres.CreateContext();

        var page = await new ItemRepository(context).GetManyInfoOrderedByGuidAsync(
            new Pagination(), guids: [box.Guid, inside.Guid, loose.Guid, otherBox.Guid], rootsOnly: true);

        Assert.Equivalent(new[] { box.Guid, loose.Guid, otherBox.Guid }, page.Items.Select(i => i.Guid));
    }

    [Fact]
    public async Task GetManyInfo_WithBothFilters_ShouldLetTheParentContainerWin()
    {
        var (box, inside, loose, otherBox) = await SaveTreeAsync();

        await using var context = postgres.CreateContext();

        var page = await new ItemRepository(context).GetManyInfoOrderedByGuidAsync(
            new Pagination(),
            guids: [box.Guid, inside.Guid, loose.Guid, otherBox.Guid],
            parentContainer: box.Guid,
            rootsOnly: true);

        Assert.Equal([inside.Guid], page.Items.Select(i => i.Guid));
    }

    [Fact]
    public async Task GetManyInfo_WithASearch_ShouldMatchTheItemNameAndNotTheArticle()
    {
        var token = Guid.NewGuid().ToString("N");
        var article = Article.NewArticle(new Name($"Article {token}"));
        article.ExternalId = new ExternalId($"EXT-{token}");
        var named = Item.CreateItem(article);
        named.SetName($"Shelf {token}");
        var unnamed = Item.CreateItem(article);

        await using (var seed = postgres.CreateContext())
        {
            seed.AddRange(article, named, unnamed);

            await seed.SaveChangesAsync();
        }

        await using var context = postgres.CreateContext();
        var repository = new ItemRepository(context);

        var byName = await repository.GetManyInfoOrderedByGuidAsync(new Pagination(), search: $"shelf {token}");
        var byExternalId = await repository.GetManyInfoOrderedByGuidAsync(new Pagination(), search: $"EXT-{token}");
        var byArticleName = await repository.GetManyInfoOrderedByGuidAsync(new Pagination(), search: $"Article {token}");

        Assert.Equal([named.Guid], byName.Items.Select(i => i.Guid));
        Assert.Empty(byExternalId.Items);
        Assert.Empty(byArticleName.Items);
    }

    [Fact]
    public async Task GetManyInfo_WithAnArticle_ShouldReturnOnlyItsItems()
    {
        var (box, inside, loose, otherBox) = await SaveTreeAsync();

        await using var context = postgres.CreateContext();

        var page = await new ItemRepository(context).GetManyInfoOrderedByGuidAsync(
            new Pagination(),
            guids: [box.Guid, inside.Guid, loose.Guid, otherBox.Guid],
            articleGuid: box.ArticleGuid);

        Assert.Equivalent(new[] { box.Guid, otherBox.Guid }, page.Items.Select(i => i.Guid));
    }
}

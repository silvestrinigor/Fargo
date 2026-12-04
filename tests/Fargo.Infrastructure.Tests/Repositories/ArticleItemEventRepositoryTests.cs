using Fargo.Application.Common.Paging;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Repositories;

public class ArticleItemEventRepositoryTests
{
    private static Scalar Qty(double amount) => Scalar.FromAmount(amount);

    private static (ArticleRepository, ItemRepository, ArticleItemEventRepository) Repos(
        Infrastructure.Persistence.FargoDbContext ctx)
        => (new ArticleRepository(ctx), new ItemRepository(ctx), new ArticleItemEventRepository(ctx));

    [Fact]
    public async Task GetMany_ShouldReturnEventsForArticle_OrderedByOccurredAt()
    {
        await using var context = TestDbContextFactory.Create();
        var (articleRepo, itemRepo, eventRepo) = Repos(context);

        var article = Article.NewArticle(new Name("Bulk sand"), ArticleTrackingMode.Event);
        articleRepo.Add(article);

        var container = Item.CreateItem(Article.NewArticleContainer(new Name("Silo")));
        itemRepo.Add(container);

        var older = ArticleItemEvent.NewCreationEvent(
            article, container, Qty(10), DateTimeOffset.UtcNow.AddHours(-2), Guid.NewGuid());
        var newer = ArticleItemEvent.NewDeletionEvent(
            article, container, Qty(4), DateTimeOffset.UtcNow.AddHours(-1), Guid.NewGuid());
        eventRepo.Add(newer);
        eventRepo.Add(older);
        await context.SaveChangesAsync();

        var page = await eventRepo.GetManyInfoAsync(
            new Pagination(new Page(1), new Limit(10)),
            articleGuid: article.Guid);

        Assert.Equal(2, page.TotalCount);
        Assert.Equal(2, page.Items.Count);
        // Ordered oldest-first.
        Assert.True(page.Items.First().OccurredAt <= page.Items.Last().OccurredAt);
        Assert.All(page.Items, e => Assert.Equal(article.Guid, e.ArticleGuid));
        Assert.Equal([ArticleItemEventType.Creation, ArticleItemEventType.Deletion], page.Items.Select(e => e.EventType));
        Assert.All(page.Items, e => Assert.Null(e.ItemGuid));
    }

    [Fact]
    public async Task GetMany_ShouldFilterByPeriod()
    {
        await using var context = TestDbContextFactory.Create();
        var (articleRepo, itemRepo, eventRepo) = Repos(context);

        var article = Article.NewArticle(new Name("Bulk sand"), ArticleTrackingMode.Event);
        articleRepo.Add(article);
        var container = Item.CreateItem(Article.NewArticleContainer(new Name("Silo")));
        itemRepo.Add(container);

        var old = ArticleItemEvent.NewCreationEvent(
            article, container, Qty(10), DateTimeOffset.UtcNow.AddDays(-10), Guid.NewGuid());
        var recent = ArticleItemEvent.NewCreationEvent(
            article, container, Qty(5), DateTimeOffset.UtcNow.AddDays(-1), Guid.NewGuid());
        eventRepo.Add(old);
        eventRepo.Add(recent);
        await context.SaveChangesAsync();

        var page = await eventRepo.GetManyInfoAsync(
            new Pagination(new Page(1), new Limit(10)),
            periodStart: DateTimeOffset.UtcNow.AddDays(-2));

        Assert.Equal(1, page.TotalCount);
        Assert.Equal(5, page.Items.Single().Quantity.Amount);
    }
}

using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.SupplyOrders;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using UnitsNet;

namespace Fargo.Core.Tests.Articles;

public class ArticleActiveTests
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Actor = Guid.Parse("7a1c0000-0000-4000-8000-0000000000ac");

    private static Article Inactive(ArticleTrackingMode mode = ArticleTrackingMode.Entity)
    {
        var article = Article.NewArticle(new Name("Widget"), mode);
        article.Deactivate();
        return article;
    }

    [Fact]
    public void NewArticle_ShouldBeActive()
        => Assert.True(Article.NewArticle(new Name("Widget")).IsActive);

    [Fact]
    public void ActivateAndDeactivate_ShouldBeIdempotent()
    {
        var article = Article.NewArticle(new Name("Widget"));

        article.Deactivate();

        article.Deactivate();
        Assert.False(article.IsActive);

        article.Activate();

        article.Activate();
        Assert.True(article.IsActive);
    }

    [Fact]
    public void CreateItem_WhenArticleInactive_ShouldThrow()
        => Assert.ThrowsAny<FargoCoreException>(() => Item.CreateItem(Inactive()));

    [Fact]
    public void CreateItem_WhenArticleReactivated_ShouldWork()
    {
        var article = Inactive();
        article.Activate();

        Assert.NotNull(Item.CreateItem(article));
    }

    [Fact]
    public void NewArticleVariation_WhenSourceInactive_ShouldThrow()
        => Assert.ThrowsAny<FargoCoreException>(
            () => Article.NewArticleVariation(new Name("Blue"), Inactive()));

    [Fact]
    public void NewArticlePack_WhenSourceInactive_ShouldThrow()
        => Assert.ThrowsAny<FargoCoreException>(
            () => Article.NewArticlePack(new Name("6-pack"), Inactive(), Scalar.FromAmount(6)));

    [Fact]
    public void NewArticleKit_WhenAComponentIsInactive_ShouldThrow()
        => Assert.ThrowsAny<FargoCoreException>(() => Article.NewArticleKit(
            new Name("Kit"),
            [(Article.NewArticle(new Name("Active")), Scalar.FromAmount(1)), (Inactive(), Scalar.FromAmount(1))]));

    [Fact]
    public void NewArticleContainer_WhenAllowedArticleInactive_ShouldThrow()
        => Assert.ThrowsAny<FargoCoreException>(() => Article.NewArticleContainer(
            new Name("Crate"), allowedArticles: [(Inactive(), null)]));

    [Fact]
    public void NewStockAddedFoundAndProducedEvents_WhenArticleInactive_ShouldThrow()
    {
        var article = Inactive(ArticleTrackingMode.Event);
        var container = Item.CreateItem(Article.NewArticleContainer(new Name("Silo")));

        Assert.ThrowsAny<FargoCoreException>(
            () => StockEvent.NewStockAddedEvent(article, container, Scalar.FromAmount(1), Instant, Actor));
        Assert.ThrowsAny<FargoCoreException>(
            () => StockEvent.NewStockFoundEvent(article, container, Scalar.FromAmount(1), Instant, Actor));
        Assert.ThrowsAny<FargoCoreException>(
            () => StockEvent.NewStockProducedEvent(article, container, Scalar.FromAmount(1), Guid.NewGuid(), Instant, Actor));
    }

    [Fact]
    public void NewStockMovedRemovedAndLostEvents_WhenArticleInactive_ShouldStillWork()
    {
        var article = Inactive(ArticleTrackingMode.Event);
        var container = Item.CreateItem(Article.NewArticleContainer(new Name("Silo")));
        var other = Item.CreateItem(Article.NewArticleContainer(new Name("Other")));

        var (origin, destination) = StockEvent.NewStockMovedEvents(article, container, other, Scalar.FromAmount(1), Instant, Actor);
        Assert.Equal(container.Guid, origin.ContainerGuid);
        Assert.Equal(other.Guid, destination.ContainerGuid);
        Assert.NotNull(StockEvent.NewStockRemovedEvent(article, container, Scalar.FromAmount(1), Instant, Actor));
        Assert.NotNull(StockEvent.NewStockLostEvent(article, container, Scalar.FromAmount(1), Instant, Actor));
    }
    [Fact]
    public void AddLine_WhenArticleInactive_ShouldThrow()
    {
        var order = SupplyOrder.NewSupplyOrder(new Name("PO-1"), Instant);

        Assert.ThrowsAny<FargoCoreException>(
            () => order.AddLine(Inactive(ArticleTrackingMode.Event), Scalar.FromAmount(1)));
    }
}

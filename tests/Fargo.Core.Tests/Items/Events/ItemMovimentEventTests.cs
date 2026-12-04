using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using UnitsNet;

namespace Fargo.Core.Tests.Items.Events;

public class ItemMovimentEventTests
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Actor = Guid.Parse("7a1c0000-0000-4000-8000-0000000000ac");

    private static Article EventArticle() =>
        Article.NewArticle(new Name("Bulk sand"), ArticleTrackingMode.Event);

    private static Article EntityArticle() =>
        Article.NewArticle(new Name("Widget"), ArticleTrackingMode.Entity);

    private static Item Container() =>
        Item.CreateItem(Article.NewArticleContainer(new Name("Silo")));

    private static Scalar Qty(double amount) => Scalar.FromAmount(amount);

    [Fact]
    public void NewMovimentEvent_WhenBetweenContainers_ShouldCapturePayload()
    {
        var article = EventArticle();
        var from = Container();
        var to = Container();

        var itemEvent = ArticleItemEvent.NewMovimentEvent(article, from, to, Qty(50), Instant, Actor);

        Assert.Equal(article.Guid, itemEvent.ArticleGuid);
        Assert.Equal(ArticleItemEventType.Moviment, itemEvent.ArticleItemEventType);

        Assert.Null(itemEvent.ItemGuid);
        Assert.Equal(50, itemEvent.Quantity.Amount);
        Assert.Equal(from.Guid, itemEvent.FromItemContainerGuid);
        Assert.Equal(to.Guid, itemEvent.ToItemContainerGuid);
    }

    [Fact]
    public void NewMovimentEvent_WhenOccurredAtProvided_ShouldBackdate()
    {
        var at = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        var itemEvent = ArticleItemEvent.NewMovimentEvent(EventArticle(), Container(), Container(), Qty(1), at, Actor);

        Assert.Equal(at, itemEvent.OccurredAt);
    }

    [Fact]
    public void NewMovimentEvent_WhenArticleIsEntityTracked_ShouldThrow()
    {
        Assert.Throws<FargoCoreException>(
            () => ArticleItemEvent.NewMovimentEvent(EntityArticle(), Container(), Container(), Qty(1), Instant, Actor));
    }

    [Fact]
    public void NewMovimentEvent_WhenQuantityNotPositive_ShouldThrow()
    {
        Assert.Throws<FargoCoreException>(
            () => ArticleItemEvent.NewMovimentEvent(EventArticle(), Container(), Container(), Qty(0), Instant, Actor));
    }

    [Fact]
    public void NewMovimentEvent_WhenAContainerIsMissing_ShouldThrow()
    {
        // Event-tracked stock always lives in a container, so a movement needs both sides.
        Assert.Throws<ArgumentNullException>(
            () => ArticleItemEvent.NewMovimentEvent(EventArticle(), null!, Container(), Qty(1), Instant, Actor));
        Assert.Throws<ArgumentNullException>(
            () => ArticleItemEvent.NewMovimentEvent(EventArticle(), Container(), null!, Qty(1), Instant, Actor));
    }

    [Fact]
    public void NewMovimentEvent_WhenOriginEqualsDestination_ShouldThrow()
    {
        var container = Container();

        Assert.Throws<FargoCoreException>(
            () => ArticleItemEvent.NewMovimentEvent(EventArticle(), container, container, Qty(1), Instant, Actor));
    }

    [Fact]
    public void NewMovimentEvent_WhenAContainerIsNotAContainerArticle_ShouldThrow()
    {
        var notAContainer = Item.CreateItem(Article.NewArticle(new Name("Loose item")));

        Assert.Throws<FargoCoreException>(
            () => ArticleItemEvent.NewMovimentEvent(EventArticle(), Container(), notAContainer, Qty(1), Instant, Actor));
        Assert.Throws<FargoCoreException>(
            () => ArticleItemEvent.NewMovimentEvent(EventArticle(), notAContainer, Container(), Qty(1), Instant, Actor));
    }

    [Fact]
    public void CreateItem_WhenArticleIsEventTracked_ShouldThrow()
    {
        Assert.Throws<FargoCoreException>(() => Item.CreateItem(EventArticle()));
    }
}
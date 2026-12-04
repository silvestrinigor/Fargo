using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using UnitsNet;

namespace Fargo.Core.Tests.Items.Events;

public class ItemLifecycleEventTests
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
    public void NewCreationEvent_ShouldRecordQuantityAndTheDestination()
    {
        var article = EventArticle();
        var container = Container();

        var itemEvent = ArticleItemEvent.NewCreationEvent(article, container, Qty(100), Instant, Actor);

        Assert.Equal(article.Guid, itemEvent.ArticleGuid);
        Assert.Equal(ArticleItemEventType.Creation, itemEvent.ArticleItemEventType);
        Assert.Null(itemEvent.ItemGuid);
        Assert.Equal(100, itemEvent.Quantity.Amount);
        Assert.Null(itemEvent.FromItemContainerGuid);
        Assert.Equal(container.Guid, itemEvent.ToItemContainerGuid);
    }

    [Fact]
    public void NewDeletionEvent_ShouldRecordQuantityAndTheOrigin()
    {
        var article = EventArticle();
        var container = Container();

        var itemEvent = ArticleItemEvent.NewDeletionEvent(article, container, Qty(3), Instant, Actor);

        Assert.Equal(article.Guid, itemEvent.ArticleGuid);
        Assert.Equal(ArticleItemEventType.Deletion, itemEvent.ArticleItemEventType);
        Assert.Equal(3, itemEvent.Quantity.Amount);
        Assert.Equal(container.Guid, itemEvent.FromItemContainerGuid);
        Assert.Null(itemEvent.ToItemContainerGuid);
    }

    [Fact]
    public void NewCreationAndDeletionEvents_WhenThereIsNoContainer_ShouldThrow()
    {
        // Event-tracked stock always lives in a container.
        Assert.Throws<ArgumentNullException>(
            () => ArticleItemEvent.NewCreationEvent(EventArticle(), null!, Qty(1), Instant, Actor));
        Assert.Throws<ArgumentNullException>(
            () => ArticleItemEvent.NewDeletionEvent(EventArticle(), null!, Qty(1), Instant, Actor));
    }

    [Fact]
    public void NewCreationEvent_WhenArticleIsEntityTracked_ShouldThrow()
    {
        Assert.Throws<FargoCoreException>(
            () => ArticleItemEvent.NewCreationEvent(EntityArticle(), Container(), Qty(1), Instant, Actor));
    }

    [Fact]
    public void NewCreationEvent_WhenQuantityNotPositive_ShouldThrow()
    {
        Assert.Throws<FargoCoreException>(
            () => ArticleItemEvent.NewCreationEvent(EventArticle(), Container(), Qty(0), Instant, Actor));
    }

    [Fact]
    public void NewDeletionEvent_WhenQuantityNotPositive_ShouldThrow()
    {
        Assert.Throws<FargoCoreException>(
            () => ArticleItemEvent.NewDeletionEvent(EventArticle(), Container(), Qty(-1), Instant, Actor));
    }

    [Fact]
    public void NewCreationEvent_WhenContainerIsNotAContainerArticle_ShouldThrow()
    {
        var notAContainer = Item.CreateItem(Article.NewArticle(new Name("Loose item")));

        Assert.Throws<FargoCoreException>(
            () => ArticleItemEvent.NewCreationEvent(EventArticle(), notAContainer, Qty(1), Instant, Actor));
    }
    [Fact]
    public void EveryFactory_ShouldRecordTheActor()
    {
        var article = EventArticle();
        var container = Container();
        var item = Item.CreateItem(EntityArticle());

        Assert.Equal(Actor, ArticleItemEvent.NewCreationEvent(article, container, Qty(1), Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ArticleItemEvent.NewDeletionEvent(article, container, Qty(1), Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ArticleItemEvent.NewMovimentEvent(article, container, Container(), Qty(1), Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ArticleItemEvent.NewItemCreatedEvent(item, Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ArticleItemEvent.NewItemMovedEvent(item, null, Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ArticleItemEvent.NewItemDeletedEvent(item, Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ArticleItemEvent.NewContainedItemDeletedEvent(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Instant, Actor).ActorGuid);
    }
}
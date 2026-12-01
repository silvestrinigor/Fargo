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
    public void NewCreationEvent_WhenNoContainer_ShouldRecordQuantity()
    {
        var article = EventArticle();

        var itemEvent = ItemEvent.NewCreationEvent(article, null, Qty(100), Instant, Actor);

        Assert.Equal(article.Guid, itemEvent.ArticleGuid);
        Assert.Equal(ItemEventType.Creation, itemEvent.ItemEventType);
        Assert.Null(itemEvent.ItemGuid);
        Assert.Equal(100, itemEvent.Quantity.Amount);
        Assert.True(itemEvent.FromNoContainer);
        Assert.Null(itemEvent.ToItemContainerGuid);
        Assert.True(itemEvent.ToNoContainer);
    }

    [Fact]
    public void NewCreationEvent_WhenInsideContainer_ShouldCaptureContainer()
    {
        var container = Container();

        var itemEvent = ItemEvent.NewCreationEvent(EventArticle(), container, Qty(5), Instant, Actor);

        Assert.Equal(ItemEventType.Creation, itemEvent.ItemEventType);
        Assert.Equal(container.Guid, itemEvent.ToItemContainerGuid);
        Assert.False(itemEvent.ToNoContainer);
        Assert.Null(itemEvent.FromItemContainerGuid);
    }

    [Fact]
    public void NewDeletionEvent_WhenValid_ShouldRecordQuantityAndContainer()
    {
        var article = EventArticle();
        var container = Container();

        var itemEvent = ItemEvent.NewDeletionEvent(article, container, Qty(3), Instant, Actor);

        Assert.Equal(article.Guid, itemEvent.ArticleGuid);
        Assert.Equal(ItemEventType.Deletion, itemEvent.ItemEventType);
        Assert.Equal(3, itemEvent.Quantity.Amount);
        Assert.Equal(container.Guid, itemEvent.FromItemContainerGuid);
        Assert.Null(itemEvent.ToItemContainerGuid);
        Assert.True(itemEvent.ToNoContainer);
    }

    [Fact]
    public void NewCreationEvent_WhenArticleIsEntityTracked_ShouldThrow()
    {
        Assert.Throws<FargoCoreException>(
            () => ItemEvent.NewCreationEvent(EntityArticle(), null, Qty(1), Instant, Actor));
    }

    [Fact]
    public void NewCreationEvent_WhenQuantityNotPositive_ShouldThrow()
    {
        Assert.Throws<FargoCoreException>(
            () => ItemEvent.NewCreationEvent(EventArticle(), null, Qty(0), Instant, Actor));
    }

    [Fact]
    public void NewDeletionEvent_WhenQuantityNotPositive_ShouldThrow()
    {
        Assert.Throws<FargoCoreException>(
            () => ItemEvent.NewDeletionEvent(EventArticle(), null, Qty(-1), Instant, Actor));
    }

    [Fact]
    public void NewCreationEvent_WhenContainerIsNotAContainerArticle_ShouldThrow()
    {
        var notAContainer = Item.CreateItem(Article.NewArticle(new Name("Loose item")));

        Assert.Throws<FargoCoreException>(
            () => ItemEvent.NewCreationEvent(EventArticle(), notAContainer, Qty(1), Instant, Actor));
    }

    [Fact]
    public void EveryFactory_ShouldRecordTheActor()
    {
        var article = EventArticle();
        var container = Container();
        var item = Item.CreateItem(EntityArticle());

        Assert.Equal(Actor, ItemEvent.NewCreationEvent(article, container, Qty(1), Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ItemEvent.NewDeletionEvent(article, container, Qty(1), Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ItemEvent.NewMovimentEvent(article, null, container, Qty(1), Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ItemEvent.NewItemCreatedEvent(item, Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ItemEvent.NewItemMovedEvent(item, null, Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ItemEvent.NewItemDeletedEvent(item, Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ItemEvent.NewContainedItemDeletedEvent(Guid.NewGuid(), Guid.NewGuid(), Instant, Actor).ActorGuid);
    }
}
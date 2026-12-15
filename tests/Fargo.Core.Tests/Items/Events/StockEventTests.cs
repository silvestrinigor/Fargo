using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using UnitsNet;

namespace Fargo.Core.Tests.Items.Events;

public class StockEventTests
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Actor = Guid.Parse("7a1c0000-0000-4000-8000-0000000000ac");

    private static Article EventArticle() =>
        Article.NewArticle(new Name("Bulk sand"), ArticleTrackingMode.Event);

    private static Item Container() =>
        Item.CreateItem(Article.NewArticleContainer(new Name("Silo")));

    private static Item EntityItem() =>
        Item.CreateItem(Article.NewArticle(new Name("Widget"), ArticleTrackingMode.Entity));

    private static Scalar Qty(double amount) => Scalar.FromAmount(amount);

    [Fact]
    public void Added_IsOwnedByTheContainer_AndIncreasesItsStock()
    {
        var article = EventArticle();
        var container = Container();

        var stockEvent = StockEvent.NewStockAddedEvent(article, container, Qty(10), Instant, Actor);

        Assert.Equal(StockEventType.StockAdded, stockEvent.StockEventType);
        Assert.Equal(EventType.Stock, stockEvent.EventType);
        Assert.Equal(container.Guid, stockEvent.ContainerGuid);
        Assert.Equal(article.Guid, stockEvent.ArticleGuid);
        Assert.Equal(StockEffect.Increase, stockEvent.StockEffect);
        Assert.Equal(10, stockEvent.Quantity.Amount);
        Assert.Null(stockEvent.CorrelationGuid);
        Assert.Equal(Instant, stockEvent.OccurredAt);
        Assert.Equal(Actor, stockEvent.ActorGuid);
    }

    [Theory]
    [InlineData(StockEventType.StockRemoved)]
    [InlineData(StockEventType.StockLost)]
    public void RemovedAndLost_DecreaseTheStockOfTheContainer(StockEventType type)
    {
        var container = Container();

        var stockEvent = type == StockEventType.StockRemoved
            ? StockEvent.NewStockRemovedEvent(EventArticle(), container, Qty(4), Instant, Actor)
            : StockEvent.NewStockLostEvent(EventArticle(), container, Qty(4), Instant, Actor);

        Assert.Equal(type, stockEvent.StockEventType);
        Assert.Equal(container.Guid, stockEvent.ContainerGuid);
        Assert.Equal(StockEffect.Decrease, stockEvent.StockEffect);
    }

    [Fact]
    public void Found_IncreasesTheStockOfTheContainer()
    {
        var container = Container();

        var stockEvent = StockEvent.NewStockFoundEvent(EventArticle(), container, Qty(4), Instant, Actor);

        Assert.Equal(container.Guid, stockEvent.ContainerGuid);
        Assert.Equal(StockEffect.Increase, stockEvent.StockEffect);
    }

    [Fact]
    public void ConsumedAndProduced_ShareTheCorrelationOfTheOperation()
    {
        var correlation = Guid.NewGuid();

        var consumed = StockEvent.NewStockConsumedEvent(EventArticle(), Container(), Qty(2), correlation, Instant, Actor);
        var produced = StockEvent.NewStockProducedEvent(EventArticle(), Container(), Qty(1), correlation, Instant, Actor);

        Assert.Equal(StockEffect.Decrease, consumed.StockEffect);
        Assert.Equal(StockEffect.Increase, produced.StockEffect);
        Assert.Equal(correlation, consumed.CorrelationGuid);
        Assert.Equal(correlation, produced.CorrelationGuid);
    }

    [Fact]
    public void Moved_IsOneEventPerContainer_ThatShareInstantAndCorrelation_AndDoNotNameEachOther()
    {
        var article = EventArticle();
        var from = Container();
        var to = Container();

        var (movedTo, movedFrom) = StockEvent.NewStockMovedEvents(article, from, to, Qty(50), Instant, Actor);

        Assert.Equal(StockEventType.StockMovedTo, movedTo.StockEventType);
        Assert.Equal(from.Guid, movedTo.ContainerGuid);
        Assert.Equal(StockEffect.Decrease, movedTo.StockEffect);

        Assert.Equal(StockEventType.StockMovedFrom, movedFrom.StockEventType);
        Assert.Equal(to.Guid, movedFrom.ContainerGuid);
        Assert.Equal(StockEffect.Increase, movedFrom.StockEffect);

        Assert.NotNull(movedTo.CorrelationGuid);
        Assert.Equal(movedTo.CorrelationGuid, movedFrom.CorrelationGuid);
        Assert.NotEqual(movedTo.Guid, movedFrom.Guid);
        Assert.Equal(movedTo.OccurredAt, movedFrom.OccurredAt);
        Assert.Equal(movedTo.Quantity, movedFrom.Quantity);
        Assert.Equal(article.Guid, movedTo.ArticleGuid);
        Assert.Equal(article.Guid, movedFrom.ArticleGuid);
    }

    [Fact]
    public void Moved_EachCallGetsItsOwnCorrelation()
    {
        var first = StockEvent.NewStockMovedEvents(EventArticle(), Container(), Container(), Qty(1), Instant, Actor);
        var second = StockEvent.NewStockMovedEvents(EventArticle(), Container(), Container(), Qty(1), Instant, Actor);

        Assert.NotEqual(first.Origin.CorrelationGuid, second.Origin.CorrelationGuid);
    }

    [Fact]
    public void Moved_ToTheSameContainer_Throws()
    {
        var container = Container();

        Assert.ThrowsAny<FargoCoreException>(
            () => StockEvent.NewStockMovedEvents(EventArticle(), container, container, Qty(1), Instant, Actor));
    }

    [Fact]
    public void Stock_WhenArticleIsEntityTracked_Throws()
    {
        var entityArticle = Article.NewArticle(new Name("Widget"), ArticleTrackingMode.Entity);

        Assert.ThrowsAny<FargoCoreException>(
            () => StockEvent.NewStockAddedEvent(entityArticle, Container(), Qty(1), Instant, Actor));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Stock_WhenQuantityIsNotStrictlyPositive_Throws(double amount)
    {
        Assert.ThrowsAny<FargoCoreException>(
            () => StockEvent.NewStockRemovedEvent(EventArticle(), Container(), Qty(amount), Instant, Actor));
    }

    [Fact]
    public void Stock_WhenOwnerIsNotAContainer_Throws()
    {
        Assert.ThrowsAny<FargoCoreException>(
            () => StockEvent.NewStockAddedEvent(EventArticle(), EntityItem(), Qty(1), Instant, Actor));
    }

    [Fact]
    public void Added_WhenArticleIsInactive_Throws()
    {
        var article = EventArticle();
        article.Deactivate();

        Assert.ThrowsAny<FargoCoreException>(
            () => StockEvent.NewStockAddedEvent(article, Container(), Qty(1), Instant, Actor));
    }

    [Fact]
    public void OpeningBalance_PositiveNetIncreasesTheStockOfTheContainer()
    {
        var articleGuid = Guid.NewGuid();
        var containerGuid = Guid.NewGuid();

        var balance = StockEvent.NewStockOpeningBalanceEvent(articleGuid, containerGuid, 6.5, Instant);

        Assert.Equal(StockEventType.StockOpeningBalance, balance.StockEventType);
        Assert.Equal(containerGuid, balance.ContainerGuid);
        Assert.Equal(articleGuid, balance.ArticleGuid);
        Assert.Equal(StockEffect.Increase, balance.StockEffect);
        Assert.Equal(6.5, balance.Quantity.Amount);
        Assert.Equal(Instant, balance.OccurredAt);
        Assert.Equal(FargoCoreWellKnowGuids.SystemActorGuid, balance.ActorGuid);
    }

    [Fact]
    public void OpeningBalance_NegativeNetDecreasesTheStockOfTheContainer_SoTheSumStaysExact()
    {
        var containerGuid = Guid.NewGuid();

        var balance = StockEvent.NewStockOpeningBalanceEvent(Guid.NewGuid(), containerGuid, -2, Instant);

        Assert.Equal(containerGuid, balance.ContainerGuid);
        Assert.Equal(StockEffect.Decrease, balance.StockEffect);
        Assert.Equal(2, balance.Quantity.Amount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void OpeningBalance_ZeroOrNonFiniteNet_Throws(double net)
    {
        Assert.ThrowsAny<FargoCoreException>(
            () => StockEvent.NewStockOpeningBalanceEvent(Guid.NewGuid(), Guid.NewGuid(), net, Instant));
    }

    [Fact]
    public void ItemStock_IsOneUnitOfTheItemArticle_OwnedByTheContainer_WithoutNamingTheItem()
    {
        var item = EntityItem();
        var containerGuid = Guid.NewGuid();
        var correlation = Guid.NewGuid();

        var stockEvent = StockEvent.NewItemStockAddedEvent(item, containerGuid, correlation, Instant, Actor);

        Assert.Equal(StockEventType.StockAdded, stockEvent.StockEventType);
        Assert.Equal(containerGuid, stockEvent.ContainerGuid);
        Assert.NotEqual(item.Guid, stockEvent.ContainerGuid);
        Assert.Equal(item.ArticleGuid, stockEvent.ArticleGuid);
        Assert.Equal(1, stockEvent.Quantity.Amount);
        Assert.Equal(StockEffect.Increase, stockEvent.StockEffect);
        Assert.Equal(correlation, stockEvent.CorrelationGuid);
    }

    [Fact]
    public void ItemStock_EachFactoryHasItsTypeAndEffect()
    {
        var item = EntityItem();
        var container = Guid.NewGuid();
        var correlation = Guid.NewGuid();

        var events = new[]
        {
            StockEvent.NewItemStockAddedEvent(item, container, correlation, Instant, Actor),
            StockEvent.NewItemStockRemovedEvent(item, container, correlation, Instant, Actor),
            StockEvent.NewItemStockLostEvent(item, container, correlation, Instant, Actor),
            StockEvent.NewItemStockFoundEvent(item, container, correlation, Instant, Actor),
            StockEvent.NewItemStockConsumedEvent(item, container, correlation, Instant, Actor),
            StockEvent.NewItemStockProducedEvent(item, container, correlation, Instant, Actor),
        };

        Assert.Equal(
            [
                (StockEventType.StockAdded, StockEffect.Increase),
                (StockEventType.StockRemoved, StockEffect.Decrease),
                (StockEventType.StockLost, StockEffect.Decrease),
                (StockEventType.StockFound, StockEffect.Increase),
                (StockEventType.StockConsumed, StockEffect.Decrease),
                (StockEventType.StockProduced, StockEffect.Increase),
            ],
            events.Select(e => (e.StockEventType, e.StockEffect)));
    }

    [Fact]
    public void ItemMove_ItemEventAndBothContainerEvents_ShareOneCorrelation()
    {
        var item = EntityItem();
        var fromGuid = Guid.NewGuid();
        var toGuid = Guid.NewGuid();
        var correlation = Guid.NewGuid();

        var itemMoved = ItemEvent.NewMovedEvent(item, fromGuid, Instant, Actor, correlation);
        var (movedTo, movedFrom) = StockEvent.NewItemStockMovedEvents(item, fromGuid, toGuid, correlation, Instant, Actor);

        Assert.Equal(item.Guid, itemMoved.ItemGuid);
        Assert.Equal(fromGuid, movedTo.ContainerGuid);
        Assert.Equal(StockEventType.StockMovedTo, movedTo.StockEventType);
        Assert.Equal(toGuid, movedFrom.ContainerGuid);
        Assert.Equal(StockEventType.StockMovedFrom, movedFrom.StockEventType);

        Assert.Equal(correlation, itemMoved.CorrelationGuid);
        Assert.All([movedTo, movedFrom], e => Assert.Equal(correlation, e.CorrelationGuid));
    }

    [Fact]
    public void ItemMove_ToTheSameContainer_Throws()
    {
        var container = Guid.NewGuid();

        Assert.ThrowsAny<FargoCoreException>(
            () => StockEvent.NewItemStockMovedEvents(EntityItem(), container, container, Guid.NewGuid(), Instant, Actor));
    }

    [Fact]
    public void ItemEvent_WithoutCorrelation_StandsAlone()
    {
        Assert.Null(ItemEvent.NewCreatedEvent(EntityItem(), Instant, Actor).CorrelationGuid);
    }

    [Fact]
    public void Relocated_BetweenContainers_IsOneMovedToAndOneMovedFrom()
    {
        var item = EntityItem();
        var from = Guid.NewGuid();
        var to = Guid.NewGuid();
        var correlation = Guid.NewGuid();

        var events = StockEvent.NewItemStockRelocatedEvents(item, from, to, correlation, Instant, Actor);

        Assert.Equal(2, events.Count);
        Assert.Equal(StockEventType.StockMovedTo, events[0].StockEventType);
        Assert.Equal(from, events[0].ContainerGuid);
        Assert.Equal(StockEffect.Decrease, events[0].StockEffect);
        Assert.Equal(StockEventType.StockMovedFrom, events[1].StockEventType);
        Assert.Equal(to, events[1].ContainerGuid);
        Assert.Equal(StockEffect.Increase, events[1].StockEffect);
        Assert.All(events, e => Assert.Equal(correlation, e.CorrelationGuid));
        Assert.All(events, e => Assert.Equal(item.ArticleGuid, e.ArticleGuid));
    }

    [Fact]
    public void Relocated_FromLoose_IsOneStockAddedInTheDestination()
    {
        var to = Guid.NewGuid();
        var correlation = Guid.NewGuid();

        var events = StockEvent.NewItemStockRelocatedEvents(EntityItem(), null, to, correlation, Instant, Actor);

        var added = Assert.Single(events);
        Assert.Equal(StockEventType.StockAdded, added.StockEventType);
        Assert.Equal(to, added.ContainerGuid);
        Assert.Equal(correlation, added.CorrelationGuid);
    }

    [Fact]
    public void Relocated_ToLoose_IsOneStockRemovedFromTheOrigin()
    {
        var from = Guid.NewGuid();
        var correlation = Guid.NewGuid();

        var events = StockEvent.NewItemStockRelocatedEvents(EntityItem(), from, null, correlation, Instant, Actor);

        var removed = Assert.Single(events);
        Assert.Equal(StockEventType.StockRemoved, removed.StockEventType);
        Assert.Equal(from, removed.ContainerGuid);
        Assert.Equal(correlation, removed.CorrelationGuid);
    }

    [Fact]
    public void Relocated_WithinTheSameContainerOrLoose_IsNoEvents()
    {
        var container = Guid.NewGuid();

        Assert.Empty(StockEvent.NewItemStockRelocatedEvents(EntityItem(), container, container, Guid.NewGuid(), Instant, Actor));
        Assert.Empty(StockEvent.NewItemStockRelocatedEvents(EntityItem(), null, null, Guid.NewGuid(), Instant, Actor));
    }
}

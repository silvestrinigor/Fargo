using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using UnitsNet;

namespace Fargo.Core.Tests.Items.Events;

public class ItemStockEventTests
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

    // A stock event carries only what concerns its container: no counterpart container and no item.
    private static void AssertOnlyContainerInformation(ItemEvent stockEvent)
    {
        Assert.Null(stockEvent.FromItemContainerGuid);
        Assert.Null(stockEvent.ToItemContainerGuid);
        Assert.Null(stockEvent.PreviousBand);
        Assert.Null(stockEvent.NewBand);
        Assert.Null(stockEvent.ExpiredWhileLost);
        Assert.Null(stockEvent.ExpiredInsideLostContainer);
    }

    [Fact]
    public void Added_IsOwnedByTheContainer_AndIncreasesItsStock()
    {
        var article = EventArticle();
        var container = Container();

        var stockEvent = ItemEvent.NewStockAddedEvent(article, container, Qty(10), Instant, Actor);

        Assert.Equal(ItemEventType.StockAdded, stockEvent.ItemEventType);
        Assert.Equal(EventType.Container, stockEvent.EventType);
        Assert.Equal(container.Guid, stockEvent.ItemGuid);
        Assert.Equal(article.Guid, stockEvent.ArticleGuid);
        Assert.Equal(StockEffect.Increase, stockEvent.StockEffect);
        Assert.Equal(10, stockEvent.Quantity!.Value.Amount);
        Assert.Null(stockEvent.CorrelationGuid);
        Assert.Equal(Instant, stockEvent.OccurredAt);
        Assert.Equal(Actor, stockEvent.ActorGuid);
        AssertOnlyContainerInformation(stockEvent);
    }

    [Theory]
    [InlineData(ItemEventType.StockRemoved)]
    [InlineData(ItemEventType.StockLost)]
    public void RemovedAndLost_DecreaseTheStockOfTheContainer(ItemEventType type)
    {
        var container = Container();

        var stockEvent = type == ItemEventType.StockRemoved
            ? ItemEvent.NewStockRemovedEvent(EventArticle(), container, Qty(4), Instant, Actor)
            : ItemEvent.NewStockLostEvent(EventArticle(), container, Qty(4), Instant, Actor);

        Assert.Equal(type, stockEvent.ItemEventType);
        Assert.Equal(container.Guid, stockEvent.ItemGuid);
        Assert.Equal(StockEffect.Decrease, stockEvent.StockEffect);
        AssertOnlyContainerInformation(stockEvent);
    }

    [Fact]
    public void Found_IncreasesTheStockOfTheContainer()
    {
        var container = Container();

        var stockEvent = ItemEvent.NewStockFoundEvent(EventArticle(), container, Qty(4), Instant, Actor);

        Assert.Equal(container.Guid, stockEvent.ItemGuid);
        Assert.Equal(StockEffect.Increase, stockEvent.StockEffect);
    }

    [Fact]
    public void ConsumedAndProduced_ShareTheCorrelationOfTheOperation()
    {
        var correlation = Guid.NewGuid();

        var consumed = ItemEvent.NewStockConsumedEvent(EventArticle(), Container(), Qty(2), correlation, Instant, Actor);
        var produced = ItemEvent.NewStockProducedEvent(EventArticle(), Container(), Qty(1), correlation, Instant, Actor);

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

        var (movedTo, movedFrom) = ItemEvent.NewStockMovedEvents(article, from, to, Qty(50), Instant, Actor);

        Assert.Equal(ItemEventType.StockMovedTo, movedTo.ItemEventType);
        Assert.Equal(from.Guid, movedTo.ItemGuid);
        Assert.Equal(StockEffect.Decrease, movedTo.StockEffect);
        AssertOnlyContainerInformation(movedTo);

        Assert.Equal(ItemEventType.StockMovedFrom, movedFrom.ItemEventType);
        Assert.Equal(to.Guid, movedFrom.ItemGuid);
        Assert.Equal(StockEffect.Increase, movedFrom.StockEffect);
        AssertOnlyContainerInformation(movedFrom);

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
        var first = ItemEvent.NewStockMovedEvents(EventArticle(), Container(), Container(), Qty(1), Instant, Actor);
        var second = ItemEvent.NewStockMovedEvents(EventArticle(), Container(), Container(), Qty(1), Instant, Actor);

        Assert.NotEqual(first.Origin.CorrelationGuid, second.Origin.CorrelationGuid);
    }

    [Fact]
    public void Moved_ToTheSameContainer_Throws()
    {
        var container = Container();

        Assert.Throws<FargoCoreException>(
            () => ItemEvent.NewStockMovedEvents(EventArticle(), container, container, Qty(1), Instant, Actor));
    }

    [Fact]
    public void Stock_WhenArticleIsEntityTracked_Throws()
    {
        var entityArticle = Article.NewArticle(new Name("Widget"), ArticleTrackingMode.Entity);

        Assert.Throws<FargoCoreException>(
            () => ItemEvent.NewStockAddedEvent(entityArticle, Container(), Qty(1), Instant, Actor));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Stock_WhenQuantityIsNotStrictlyPositive_Throws(double amount)
    {
        Assert.Throws<FargoCoreException>(
            () => ItemEvent.NewStockRemovedEvent(EventArticle(), Container(), Qty(amount), Instant, Actor));
    }

    [Fact]
    public void Stock_WhenOwnerIsNotAContainer_Throws()
    {
        Assert.Throws<FargoCoreException>(
            () => ItemEvent.NewStockAddedEvent(EventArticle(), EntityItem(), Qty(1), Instant, Actor));
    }

    [Fact]
    public void Added_WhenArticleIsInactive_Throws()
    {
        var article = EventArticle();
        article.Deactivate();

        Assert.Throws<FargoCoreException>(
            () => ItemEvent.NewStockAddedEvent(article, Container(), Qty(1), Instant, Actor));
    }

    [Fact]
    public void OpeningBalance_PositiveNetIncreasesTheStockOfTheContainer()
    {
        var articleGuid = Guid.NewGuid();
        var containerGuid = Guid.NewGuid();

        var balance = ItemEvent.NewStockOpeningBalanceEvent(articleGuid, containerGuid, 6.5, Instant);

        Assert.Equal(ItemEventType.StockOpeningBalance, balance.ItemEventType);
        Assert.Equal(containerGuid, balance.ItemGuid);
        Assert.Equal(articleGuid, balance.ArticleGuid);
        Assert.Equal(StockEffect.Increase, balance.StockEffect);
        Assert.Equal(6.5, balance.Quantity!.Value.Amount);
        Assert.Equal(Instant, balance.OccurredAt);
        Assert.Equal(FargoCoreWellKnowGuids.SystemActorGuid, balance.ActorGuid);
        AssertOnlyContainerInformation(balance);
    }

    [Fact]
    public void OpeningBalance_NegativeNetDecreasesTheStockOfTheContainer_SoTheSumStaysExact()
    {
        var containerGuid = Guid.NewGuid();

        var balance = ItemEvent.NewStockOpeningBalanceEvent(Guid.NewGuid(), containerGuid, -2, Instant);

        Assert.Equal(containerGuid, balance.ItemGuid);
        Assert.Equal(StockEffect.Decrease, balance.StockEffect);
        Assert.Equal(2, balance.Quantity!.Value.Amount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void OpeningBalance_ZeroOrNonFiniteNet_Throws(double net)
    {
        Assert.Throws<FargoCoreException>(
            () => ItemEvent.NewStockOpeningBalanceEvent(Guid.NewGuid(), Guid.NewGuid(), net, Instant));
    }

    [Fact]
    public void ItemStock_IsOneUnitOfTheItemArticle_OwnedByTheContainer_WithoutNamingTheItem()
    {
        var item = EntityItem();
        var containerGuid = Guid.NewGuid();
        var correlation = Guid.NewGuid();

        var stockEvent = ItemEvent.NewItemStockAddedEvent(item, containerGuid, correlation, Instant, Actor);

        Assert.Equal(ItemEventType.StockAdded, stockEvent.ItemEventType);
        Assert.Equal(containerGuid, stockEvent.ItemGuid);
        Assert.NotEqual(item.Guid, stockEvent.ItemGuid);
        Assert.Equal(item.ArticleGuid, stockEvent.ArticleGuid);
        Assert.Equal(1, stockEvent.Quantity!.Value.Amount);
        Assert.Equal(StockEffect.Increase, stockEvent.StockEffect);
        Assert.Equal(correlation, stockEvent.CorrelationGuid);
        AssertOnlyContainerInformation(stockEvent);
    }

    [Fact]
    public void ItemStock_EachFactoryHasItsTypeAndEffect()
    {
        var item = EntityItem();
        var container = Guid.NewGuid();
        var correlation = Guid.NewGuid();

        var events = new[]
        {
            ItemEvent.NewItemStockAddedEvent(item, container, correlation, Instant, Actor),
            ItemEvent.NewItemStockRemovedEvent(item, container, correlation, Instant, Actor),
            ItemEvent.NewItemStockLostEvent(item, container, correlation, Instant, Actor),
            ItemEvent.NewItemStockFoundEvent(item, container, correlation, Instant, Actor),
            ItemEvent.NewItemStockConsumedEvent(item, container, correlation, Instant, Actor),
            ItemEvent.NewItemStockProducedEvent(item, container, correlation, Instant, Actor),
        };

        Assert.Equal(
            [
                (ItemEventType.StockAdded, StockEffect.Increase),
                (ItemEventType.StockRemoved, StockEffect.Decrease),
                (ItemEventType.StockLost, StockEffect.Decrease),
                (ItemEventType.StockFound, StockEffect.Increase),
                (ItemEventType.StockConsumed, StockEffect.Decrease),
                (ItemEventType.StockProduced, StockEffect.Increase),
            ],
            events.Select(e => (e.ItemEventType, e.StockEffect!.Value)));
    }

    [Fact]
    public void ItemMove_ItemEventAndBothContainerEvents_ShareOneCorrelation()
    {
        var item = EntityItem();
        var fromGuid = Guid.NewGuid();
        var toGuid = Guid.NewGuid();
        var correlation = Guid.NewGuid();

        var itemMoved = ItemEvent.NewMovedEvent(item, fromGuid, Instant, Actor, correlation);
        var (movedTo, movedFrom) = ItemEvent.NewItemStockMovedEvents(item, fromGuid, toGuid, correlation, Instant, Actor);

        Assert.Equal(item.Guid, itemMoved.ItemGuid);
        Assert.Equal(fromGuid, movedTo.ItemGuid);
        Assert.Equal(ItemEventType.StockMovedTo, movedTo.ItemEventType);
        Assert.Equal(toGuid, movedFrom.ItemGuid);
        Assert.Equal(ItemEventType.StockMovedFrom, movedFrom.ItemEventType);

        Assert.All([itemMoved, movedTo, movedFrom], e => Assert.Equal(correlation, e.CorrelationGuid));
    }

    [Fact]
    public void ItemMove_ToTheSameContainer_Throws()
    {
        var container = Guid.NewGuid();

        Assert.Throws<FargoCoreException>(
            () => ItemEvent.NewItemStockMovedEvents(EntityItem(), container, container, Guid.NewGuid(), Instant, Actor));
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

        var events = ItemEvent.NewItemStockRelocatedEvents(item, from, to, correlation, Instant, Actor);

        Assert.Equal(2, events.Count);
        Assert.Equal(ItemEventType.StockMovedTo, events[0].ItemEventType);
        Assert.Equal(from, events[0].ItemGuid);
        Assert.Equal(StockEffect.Decrease, events[0].StockEffect);
        Assert.Equal(ItemEventType.StockMovedFrom, events[1].ItemEventType);
        Assert.Equal(to, events[1].ItemGuid);
        Assert.Equal(StockEffect.Increase, events[1].StockEffect);
        Assert.All(events, e => Assert.Equal(correlation, e.CorrelationGuid));
        Assert.All(events, e => Assert.Equal(item.ArticleGuid, e.ArticleGuid));
    }

    [Fact]
    public void Relocated_FromLoose_IsOneStockAddedInTheDestination()
    {
        var to = Guid.NewGuid();
        var correlation = Guid.NewGuid();

        var events = ItemEvent.NewItemStockRelocatedEvents(EntityItem(), null, to, correlation, Instant, Actor);

        var added = Assert.Single(events);
        Assert.Equal(ItemEventType.StockAdded, added.ItemEventType);
        Assert.Equal(to, added.ItemGuid);
        Assert.Equal(correlation, added.CorrelationGuid);
    }

    [Fact]
    public void Relocated_ToLoose_IsOneStockRemovedFromTheOrigin()
    {
        var from = Guid.NewGuid();
        var correlation = Guid.NewGuid();

        var events = ItemEvent.NewItemStockRelocatedEvents(EntityItem(), from, null, correlation, Instant, Actor);

        var removed = Assert.Single(events);
        Assert.Equal(ItemEventType.StockRemoved, removed.ItemEventType);
        Assert.Equal(from, removed.ItemGuid);
        Assert.Equal(correlation, removed.CorrelationGuid);
    }

    [Fact]
    public void Relocated_WithinTheSameContainerOrLoose_IsNoEvents()
    {
        var container = Guid.NewGuid();

        Assert.Empty(ItemEvent.NewItemStockRelocatedEvents(EntityItem(), container, container, Guid.NewGuid(), Instant, Actor));
        Assert.Empty(ItemEvent.NewItemStockRelocatedEvents(EntityItem(), null, null, Guid.NewGuid(), Instant, Actor));
    }}

using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;

namespace Fargo.Core.Tests.Items.Events;

public class ItemEntityEventTests
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Actor = Guid.Parse("7a1c0000-0000-4000-8000-0000000000ac");

    private static Item Widget() => Item.CreateItem(Article.NewArticle(new Name("Widget")));

    private static Item Container() => Item.CreateItem(Article.NewArticleContainer(new Name("Box")));

    [Fact]
    public void NewItemCreatedEvent_WhenInsideContainer_ShouldRecordTheContainerAndTheItem()
    {
        var item = Widget();
        var container = Container();
        item.PlaceInsideContainer(container);

        var itemEvent = ArticleItemEvent.NewItemCreatedEvent(item, Instant, Actor);

        Assert.Equal(ArticleItemEventType.Creation, itemEvent.ArticleItemEventType);
        Assert.Equal(item.Guid, itemEvent.ItemGuid);
        Assert.Equal(item.ArticleGuid, itemEvent.ArticleGuid);
        Assert.Equal(1, itemEvent.Quantity.Amount);
        Assert.Null(itemEvent.FromItemContainerGuid);
        Assert.Equal(container.Guid, itemEvent.ToItemContainerGuid);
        Assert.NotNull(itemEvent.ToItemContainerGuid);
    }

    [Fact]
    public void NewItemCreatedEvent_WhenNotInAContainer_ShouldFlagNoDestination()
    {
        var itemEvent = ArticleItemEvent.NewItemCreatedEvent(Widget(), Instant, Actor);

        Assert.Null(itemEvent.ToItemContainerGuid);
        Assert.Null(itemEvent.ToItemContainerGuid);
    }

    [Fact]
    public void NewItemMovedEvent_ShouldRecordThePreviousAndTheCurrentContainer()
    {
        var item = Widget();
        var first = Container();
        var second = Container();
        item.PlaceInsideContainer(first);
        item.PlaceInsideContainer(second);

        var itemEvent = ArticleItemEvent.NewItemMovedEvent(item, first.Guid, Instant, Actor);

        Assert.Equal(ArticleItemEventType.Moviment, itemEvent.ArticleItemEventType);
        Assert.Equal(first.Guid, itemEvent.FromItemContainerGuid);
        Assert.NotNull(itemEvent.FromItemContainerGuid);
        Assert.Equal(second.Guid, itemEvent.ToItemContainerGuid);
    }

    [Fact]
    public void NewItemMovedEvent_WhenRemovedFromAllContainers_ShouldFlagNoDestination()
    {
        var item = Widget();
        var container = Container();
        item.PlaceInsideContainer(container);
        item.RemoveFromContainers();

        var itemEvent = ArticleItemEvent.NewItemMovedEvent(item, container.Guid, Instant, Actor);

        Assert.Equal(container.Guid, itemEvent.FromItemContainerGuid);
        Assert.Null(itemEvent.ToItemContainerGuid);
        Assert.Null(itemEvent.ToItemContainerGuid);
    }

    [Fact]
    public void NewItemDeletedEvent_ShouldRecordTheContainerTheItemWasIn()
    {
        var item = Widget();
        var container = Container();
        item.PlaceInsideContainer(container);

        var itemEvent = ArticleItemEvent.NewItemDeletedEvent(item, Instant, Actor);

        Assert.Equal(ArticleItemEventType.Deletion, itemEvent.ArticleItemEventType);
        Assert.Equal(container.Guid, itemEvent.FromItemContainerGuid);
        Assert.Null(itemEvent.ToItemContainerGuid);
    }

    [Fact]
    public void NewContainedItemDeletedEvent_ShouldRecordTheParentTheItemHad()
    {
        var itemGuid = Guid.NewGuid();
        var articleGuid = Guid.NewGuid();
        var parentGuid = Guid.NewGuid();

        var itemEvent = ArticleItemEvent.NewContainedItemDeletedEvent(itemGuid, articleGuid, parentGuid, Instant, Actor);

        Assert.Equal(itemGuid, itemEvent.ItemGuid);
        Assert.Equal(articleGuid, itemEvent.ArticleGuid);
        Assert.Equal(parentGuid, itemEvent.FromItemContainerGuid);
        Assert.Null(itemEvent.ToItemContainerGuid);
    }
}

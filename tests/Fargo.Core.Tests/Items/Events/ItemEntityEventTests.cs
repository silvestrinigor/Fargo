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
    public void NewCreatedEvent_WhenInsideContainer_ShouldRecordTheContainerAndTheItem()
    {
        var item = Widget();
        var container = Container();
        item.PlaceInsideContainer(container);

        var itemEvent = ItemEvent.NewCreatedEvent(item, Instant, Actor);

        Assert.Equal(ItemEventType.Created, itemEvent.ItemEventType);
        Assert.Equal(item.Guid, itemEvent.ItemGuid);
        Assert.Null(itemEvent.FromItemContainerGuid);
        Assert.Equal(container.Guid, itemEvent.ToItemContainerGuid);
    }

    [Fact]
    public void NewCreatedEvent_WhenNotInAContainer_ShouldFlagNoDestination()
    {
        var itemEvent = ItemEvent.NewCreatedEvent(Widget(), Instant, Actor);

        Assert.Null(itemEvent.ToItemContainerGuid);
    }

    [Fact]
    public void NewMovedEvent_ShouldRecordThePreviousAndTheCurrentContainer()
    {
        var item = Widget();
        var first = Container();
        var second = Container();
        item.PlaceInsideContainer(first);

        item.PlaceInsideContainer(second);

        var itemEvent = ItemEvent.NewMovedEvent(item, first.Guid, Instant, Actor);

        Assert.Equal(ItemEventType.Moved, itemEvent.ItemEventType);
        Assert.Equal(first.Guid, itemEvent.FromItemContainerGuid);
        Assert.Equal(second.Guid, itemEvent.ToItemContainerGuid);
    }

    [Fact]
    public void NewMovedEvent_WhenRemovedFromAllContainers_ShouldFlagNoDestination()
    {
        var item = Widget();
        var container = Container();
        item.PlaceInsideContainer(container);

        item.RemoveFromContainers();

        var itemEvent = ItemEvent.NewMovedEvent(item, container.Guid, Instant, Actor);

        Assert.Equal(container.Guid, itemEvent.FromItemContainerGuid);
        Assert.Null(itemEvent.ToItemContainerGuid);
    }

    [Fact]
    public void EveryItemFactory_ShouldRecordTheActor()
    {
        var item = Widget();

        Assert.Equal(Actor, ItemEvent.NewCreatedEvent(item, Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ItemEvent.NewMovedEvent(item, null, Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ItemEvent.NewLostEvent(item, Instant, Actor).ActorGuid);
        Assert.Equal(Actor, ItemEvent.NewFoundEvent(item, Instant, Actor).ActorGuid);
    }

    [Fact]
    public void CreateItem_WhenArticleIsEventTracked_ShouldThrow()
    {
        Assert.Throws<Fargo.Core.Common.FargoCoreException>(
            () => Item.CreateItem(Article.NewArticle(new Name("Bulk sand"), ArticleTrackingMode.Event)));
    }
}

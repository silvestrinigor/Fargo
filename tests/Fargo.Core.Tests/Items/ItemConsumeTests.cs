using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using UnitsNet.NumberExtensions.NumberToScalar;

namespace Fargo.Core.Tests.Items;

public class ItemConsumeTests
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Who = Guid.Parse("7a1c0000-0000-4000-8000-0000000000ac");

    private static Item Container() => Item.CreateItem(Article.NewArticleContainer(new Name("Box")));

    private static Item KitItem() => Item.CreateItem(Article.NewArticleKit(
        new Name("Kit"), [(Article.NewArticle(new Name("Part")), 1.Amount())]));

    private static Item Component(Item container)
    {
        var item = Item.CreateItem(Article.NewArticle(new Name("Part")));
        item.PlaceInsideContainer(container);

        return item;
    }

    [Fact]
    public void Consume_PlacesTheItemInTheKitItem_AndMarksItConsumed()
    {
        var box = Container();
        var component = Component(box);
        var kitItem = KitItem();

        component.Consume(kitItem);

        Assert.Equal(ItemStatus.Consumed, component.Status);
        Assert.Equal(kitItem.Guid, component.ParentItemContainerGuid);
    }

    [Fact]
    public void ValidateCanBeDeleted_RejectsAConsumedItem()
    {
        var component = Component(Container());
        component.Consume(KitItem());

        var exception = Assert.Throws<FargoCoreException>(component.ValidateCanBeDeleted);

        Assert.Equal(FargoErrorType.InvalidOperation, exception.ErrorType);
    }

    [Fact]
    public void ValidateCanBeDeleted_AcceptsAnActiveItem_AndARestoredOne()
    {
        var box = Container();
        var component = Component(box);

        component.ValidateCanBeDeleted();

        component.Consume(KitItem());
        component.Restore(box);

        component.ValidateCanBeDeleted();
    }

    [Fact]
    public void Consume_RejectsAnItemThatIsNotActive()
    {
        var component = Component(Container());
        component.MarkLost();

        Assert.Throws<FargoCoreException>(() => component.Consume(KitItem()));
    }

    [Fact]
    public void Restore_PlacesTheItemBackInAContainer_AndMarksItActive()
    {
        var box = Container();
        var component = Component(box);
        var kitItem = KitItem();
        component.Consume(kitItem);
        var destination = Container();

        component.Restore(destination);

        Assert.Equal(ItemStatus.Active, component.Status);
        Assert.Equal(destination.Guid, component.ParentItemContainerGuid);
    }

    [Fact]
    public void Restore_RejectsAnItemThatIsNotConsumed()
    {
        var component = Component(Container());

        Assert.Throws<FargoCoreException>(() => component.Restore(Container()));
    }

    [Fact]
    public void AConsumedItem_CannotBeMovedLostFixedOrRepartitioned()
    {
        var component = Component(Container());
        component.Consume(KitItem());

        Assert.Throws<FargoCoreException>(() => component.PlaceInsideContainer(Container()));
        Assert.Throws<FargoCoreException>(() => component.RemoveFromContainers());
        Assert.Throws<FargoCoreException>(() => component.MarkLost());
        Assert.Throws<FargoCoreException>(() => component.Fix());
    }

    [Fact]
    public void TheConsumedAndRestoredEvents_RecordTheMovement()
    {
        var box = Container();
        var component = Component(box);
        var kitItem = KitItem();

        component.Consume(kitItem);
        var consumed = ArticleItemEvent.NewItemConsumedEvent(component, box.Guid, Instant, Who);
        var consumedHistory = ItemEvent.NewConsumedEvent(component, box.Guid, Instant, Who);

        Assert.Equal(ArticleItemEventType.Consumed, consumed.ArticleItemEventType);
        Assert.Equal(box.Guid, consumed.FromItemContainerGuid);
        Assert.Null(consumed.ToItemContainerGuid);
        Assert.Equal(ItemEventType.Consumed, consumedHistory.ItemEventType);

        var destination = Container();
        component.Restore(destination);
        var produced = ArticleItemEvent.NewItemProducedEvent(component, Instant, Who);
        var restoredHistory = ItemEvent.NewRestoredEvent(component, Instant, Who);

        Assert.Equal(ArticleItemEventType.Produced, produced.ArticleItemEventType);
        Assert.Equal(destination.Guid, produced.ToItemContainerGuid);
        Assert.Null(produced.FromItemContainerGuid);
        Assert.Equal(ItemEventType.Restored, restoredHistory.ItemEventType);
        Assert.Equal(destination.Guid, restoredHistory.ToItemContainerGuid);
    }
}

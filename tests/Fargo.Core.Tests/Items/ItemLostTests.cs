using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using UnitsNet;

namespace Fargo.Core.Tests.Items;

public class ItemLostTests
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Who = Guid.Parse("7a1c0000-0000-4000-8000-0000000000ac");

    private static Item Box() => Item.CreateItem(Article.NewArticleContainer(new Name("Box")));

    private static Item Tool() => Item.CreateItem(Article.NewArticle(new Name("Tool")));

    private static Item ToolIn(Item box)
    {
        var tool = Tool();
        tool.PlaceInsideContainer(box);

        return tool;
    }

    [Fact]
    public void MarkLost_TakesTheItemOutOfItsContainer_AndRemembersIt()
    {
        var box = Box();
        var tool = ToolIn(box);

        tool.MarkLost();

        Assert.Equal(ItemStatus.Lost, tool.Status);
        Assert.Null(tool.ParentItemContainerGuid);
        Assert.Null(tool.ParentItemContainer);
        Assert.Equal(box.Guid, tool.LostFromContainerGuid);
    }

    [Fact]
    public void MarkLost_OfALooseItem_RemembersNothing()
    {
        var tool = Tool();

        tool.MarkLost();

        Assert.Equal(ItemStatus.Lost, tool.Status);
        Assert.Null(tool.LostFromContainerGuid);
    }

    [Fact]
    public void MarkLost_IsIdempotent_AndKeepsTheFirstContainer()
    {
        var box = Box();
        var tool = ToolIn(box);
        tool.MarkLost();

        tool.MarkLost();

        Assert.Equal(box.Guid, tool.LostFromContainerGuid);
    }

    [Fact]
    public void MarkLost_RejectsAFixedItem()
    {
        var tool = ToolIn(Box());
        tool.Fix();

        Assert.Throws<FargoCoreException>(tool.MarkLost);
        Assert.Equal(ItemStatus.Active, tool.Status);
    }

    [Fact]
    public void WhatIsInsideALostContainer_StaysInsideIt()
    {
        var crate = Box();
        var tool = ToolIn(crate);

        crate.MarkLost();

        Assert.Equal(crate.Guid, tool.ParentItemContainerGuid);
        Assert.Equal(ItemStatus.Active, tool.Status);
    }

    [Fact]
    public void MarkFound_PutsTheItemInTheDestination()
    {
        var tool = ToolIn(Box());
        tool.MarkLost();
        var other = Box();

        tool.MarkFound(other);

        Assert.Equal(ItemStatus.Active, tool.Status);
        Assert.Equal(other.Guid, tool.ParentItemContainerGuid);
        Assert.Null(tool.LostFromContainerGuid);
    }

    [Fact]
    public void MarkFound_WithoutADestination_LeavesTheItemLoose()
    {
        var tool = ToolIn(Box());
        tool.MarkLost();

        tool.MarkFound(null);

        Assert.Equal(ItemStatus.Active, tool.Status);
        Assert.Null(tool.ParentItemContainerGuid);
    }

    [Fact]
    public void MarkFound_OfAnItemThatIsNotLost_DoesNothing()
    {
        var box = Box();
        var tool = ToolIn(box);

        tool.MarkFound(Box());

        Assert.Equal(box.Guid, tool.ParentItemContainerGuid);
    }

    [Fact]
    public void ALostItem_CannotBePlacedInsideAContainer()
    {
        var tool = Tool();
        tool.MarkLost();

        Assert.Throws<FargoCoreException>(() => tool.PlaceInsideContainer(Box()));
    }

    [Fact]
    public void NothingCanBePlacedInsideALostContainer()
    {
        var crate = Box();
        crate.MarkLost();

        Assert.Throws<FargoCoreException>(() => Tool().PlaceInsideContainer(crate));
    }

    [Fact]
    public void MarkFound_IntoALostContainer_IsRejected()
    {
        var tool = ToolIn(Box());
        tool.MarkLost();
        var lostBox = Box();
        lostBox.MarkLost();

        Assert.Throws<FargoCoreException>(() => tool.MarkFound(lostBox));
    }

    [Fact]
    public void TheLostEventOfAnItem_LeavesItsContainer_AndTheFoundEventEntersOne()
    {
        var box = Box();
        var tool = ToolIn(box);
        tool.MarkLost();

        var lost = ArticleItemEvent.NewItemLostEvent(tool, box.Guid, Instant, Who);

        Assert.Equal(ArticleItemEventType.Lost, lost.ArticleItemEventType);
        Assert.Equal(tool.Guid, lost.ItemGuid);
        Assert.Equal(box.Guid, lost.FromItemContainerGuid);
        Assert.Null(lost.ToItemContainerGuid);

        tool.MarkFound(box);
        var found = ArticleItemEvent.NewItemFoundEvent(tool, Instant, Who);

        Assert.Equal(ArticleItemEventType.Found, found.ArticleItemEventType);
        Assert.Null(found.FromItemContainerGuid);
        Assert.Equal(box.Guid, found.ToItemContainerGuid);
    }

    [Fact]
    public void TheLostAndFoundEvents_OfEventTrackedStock_AreOriginOnlyAndDestinationOnly()
    {
        var sand = Article.NewArticle(new Name("Sand"), ArticleTrackingMode.Event);
        var box = Box();

        var lost = ArticleItemEvent.NewLostEvent(sand, box, Scalar.FromAmount(3), Instant, Who);
        var found = ArticleItemEvent.NewFoundEvent(sand, box, Scalar.FromAmount(2), Instant, Who);

        Assert.Null(lost.ItemGuid);
        Assert.Equal(box.Guid, lost.FromItemContainerGuid);
        Assert.Null(lost.ToItemContainerGuid);
        Assert.Equal(box.Guid, found.ToItemContainerGuid);
        Assert.Null(found.FromItemContainerGuid);
        Assert.Equal(EventType.Item, lost.EventType);
    }

    [Fact]
    public void StockCannotEnterALostContainer()
    {
        var sand = Article.NewArticle(new Name("Sand"), ArticleTrackingMode.Event);
        var healthy = Box();
        var lostBox = Box();
        lostBox.MarkLost();

        Assert.Throws<FargoCoreException>(() => ArticleItemEvent.NewCreationEvent(sand, lostBox, Scalar.FromAmount(1), Instant, Who));
        Assert.Throws<FargoCoreException>(() => ArticleItemEvent.NewFoundEvent(sand, lostBox, Scalar.FromAmount(1), Instant, Who));
        Assert.Throws<FargoCoreException>(() => ArticleItemEvent.NewMovimentEvent(sand, healthy, lostBox, Scalar.FromAmount(1), Instant, Who));

        // Stock can still leave it.
        ArticleItemEvent.NewLostEvent(sand, lostBox, Scalar.FromAmount(1), Instant, Who);
        ArticleItemEvent.NewDeletionEvent(sand, lostBox, Scalar.FromAmount(1), Instant, Who);
        ArticleItemEvent.NewMovimentEvent(sand, lostBox, healthy, Scalar.FromAmount(1), Instant, Who);
    }
}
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
    public void MarkLost_KeepsTheItemInItsContainer()
    {
        var box = Box();
        var tool = ToolIn(box);

        tool.MarkLost();

        Assert.Equal(ItemStatus.Lost, tool.Status);
        Assert.Equal(box.Guid, tool.ParentItemContainerGuid);
    }

    [Fact]
    public void MarkLost_IsIdempotent()
    {
        var box = Box();
        var tool = ToolIn(box);
        tool.MarkLost();

        tool.MarkLost();

        Assert.Equal(ItemStatus.Lost, tool.Status);
        Assert.Equal(box.Guid, tool.ParentItemContainerGuid);
    }

    [Fact]
    public void MarkLost_IsAllowedForAFixedItem()
    {
        var tool = ToolIn(Box());
        tool.Fix();

        tool.MarkLost();

        Assert.Equal(ItemStatus.Lost, tool.Status);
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
    public void MarkFound_KeepsTheItemWhereItIs()
    {
        var box = Box();
        var tool = ToolIn(box);
        tool.MarkLost();

        tool.MarkFound();

        Assert.Equal(ItemStatus.Active, tool.Status);
        Assert.Equal(box.Guid, tool.ParentItemContainerGuid);
    }

    [Fact]
    public void MarkFound_OfAnItemThatIsNotLost_DoesNothing()
    {
        var box = Box();
        var tool = ToolIn(box);

        tool.MarkFound();

        Assert.Equal(ItemStatus.Active, tool.Status);
        Assert.Equal(box.Guid, tool.ParentItemContainerGuid);
    }

    [Fact]
    public void ALostItem_CanBeMovedToAnotherContainer()
    {
        var box = Box();
        var tool = ToolIn(box);
        tool.MarkLost();
        var other = Box();

        tool.PlaceInsideContainer(other);

        Assert.Equal(other.Guid, tool.ParentItemContainerGuid);
        Assert.Equal(ItemStatus.Lost, tool.Status);
    }

    [Fact]
    public void TheLostEventOfAnItem_KeepsItsContainer_AndTheFoundEventEntersOne()
    {
        var box = Box();
        var tool = ToolIn(box);
        tool.MarkLost();

        var lost = ItemEvent.NewLostEvent(tool, Instant, Who);

        Assert.Equal(ItemEventType.Lost, lost.ItemEventType);
        Assert.Equal(tool.Guid, lost.ItemGuid);
        Assert.Equal(box.Guid, lost.FromItemContainerGuid);
        Assert.Null(lost.ToItemContainerGuid);

        tool.MarkFound();
        var found = ItemEvent.NewFoundEvent(tool, Instant, Who);

        Assert.Equal(ItemEventType.Found, found.ItemEventType);
        Assert.Null(found.FromItemContainerGuid);
        Assert.Equal(box.Guid, found.ToItemContainerGuid);
    }

    [Fact]
    public void TheLostAndFoundEvents_OfEventTrackedStock_AreOwnedByTheContainer()
    {
        var sand = Article.NewArticle(new Name("Sand"), ArticleTrackingMode.Event);
        var box = Box();

        var lost = StockEvent.NewStockLostEvent(sand, box, Scalar.FromAmount(3), Instant, Who);
        var found = StockEvent.NewStockFoundEvent(sand, box, Scalar.FromAmount(2), Instant, Who);

        Assert.Equal(box.Guid, lost.ContainerGuid);
        Assert.Equal(StockEffect.Decrease, lost.StockEffect);
        Assert.Equal(box.Guid, found.ContainerGuid);
        Assert.Equal(StockEffect.Increase, found.StockEffect);
        Assert.Equal(EventType.Stock, lost.EventType);
    }
}

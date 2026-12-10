using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.SupplyOrders;
using Fargo.Core.Informations;
using UnitsNet;

namespace Fargo.Core.Tests.SupplyOrders;

public class SupplyOrderPlacementTests
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static SupplyOrder DraftWithALine()
    {
        var order = SupplyOrder.NewSupplyOrder(new Name("PO-1"), Instant);
        order.AddLine(Article.NewArticle(new Name("Sand"), ArticleTrackingMode.Event), Scalar.FromAmount(10));
        return order;
    }

    [Fact]
    public void Place_WithoutAReceivingContainer_ShouldThrow()
    {
        var order = DraftWithALine();

        Assert.Throws<FargoCoreException>(() => order.Place(Instant));

        Assert.Equal(SupplyOrderStatus.Draft, order.Status);
    }

    [Fact]
    public void Place_WithAReceivingContainer_ShouldPlaceTheOrder()
    {
        var order = DraftWithALine();
        order.SetReceivingContainer(Item.CreateItem(Article.NewArticleContainer(new Name("Dock"))));

        order.Place(Instant);

        Assert.Equal(SupplyOrderStatus.Placed, order.Status);
        Assert.Equal(Instant, order.PlacedAt);
    }

    [Fact]
    public void Place_AfterTheReceivingContainerWasCleared_ShouldThrow()
    {
        var order = DraftWithALine();
        order.SetReceivingContainer(Item.CreateItem(Article.NewArticleContainer(new Name("Dock"))));

        order.SetReceivingContainer(null);

        Assert.Throws<FargoCoreException>(() => order.Place(Instant));
    }
}

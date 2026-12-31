using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.SupplyOrders;
using Fargo.Core.Informations;
using UnitsNet;

namespace Fargo.Core.Tests.SupplyOrders;

public class SupplyOrderLineTrackingTests
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static SupplyOrder Draft() => SupplyOrder.NewSupplyOrder(new Name("PO-1"), Instant);

    [Fact]
    public void AddLine_WithEntityTrackedArticleAndWholeQuantity_ShouldAddTheLine()
    {
        var order = Draft();

        var line = order.AddLine(Article.NewArticle(new Name("Serial widget"), ArticleTrackingMode.Entity), Scalar.FromAmount(3));

        Assert.Equal(3d, line.OrderedQuantity.Value);
        Assert.Single(order.Lines);
    }

    [Fact]
    public void AddLine_WithEntityTrackedArticleAndFractionalQuantity_ShouldThrow()
    {
        var order = Draft();

        var ex = Assert.ThrowsAny<FargoCoreException>(
            () => order.AddLine(Article.NewArticle(new Name("Serial widget"), ArticleTrackingMode.Entity), Scalar.FromAmount(2.5)));

        Assert.Equal(FargoErrorCodes.SupplyOrderOrderedQuantityNotWhole, ex.Code);
        Assert.Empty(order.Lines);
    }

    [Fact]
    public void AddLine_WithEventTrackedArticleAndFractionalQuantity_ShouldBeAllowed()
    {
        var order = Draft();

        var line = order.AddLine(Article.NewArticle(new Name("Bulk sand"), ArticleTrackingMode.Event), Scalar.FromAmount(10.5));

        Assert.Equal(10.5d, line.OrderedQuantity.Value);
    }

    [Fact]
    public void ChangeLineQuantity_ToFractionalForEntityTracked_ShouldThrow()
    {
        var order = Draft();
        var article = Article.NewArticle(new Name("Serial widget"), ArticleTrackingMode.Entity);
        order.AddLine(article, Scalar.FromAmount(3));

        Assert.ThrowsAny<FargoCoreException>(() => order.ChangeLineQuantity(article.Guid, Scalar.FromAmount(1.5)));
    }
}

using Fargo.Core.Common;
using Fargo.Core.Events;

namespace Fargo.Core.Tests.Items.Events;

public class ArticleItemEventOpeningBalanceTests
{
    private static readonly DateTimeOffset Cutoff = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Guid ArticleGuid = Guid.Parse("a1000000-0000-4000-8000-000000000001");

    private static readonly Guid ContainerGuid = Guid.Parse("c1000000-0000-4000-8000-000000000001");

    [Fact]
    public void PositiveNet_EntersTheContainer()
    {
        var balance = ArticleItemEvent.NewOpeningBalanceEvent(ArticleGuid, ContainerGuid, 6.5, Cutoff);

        Assert.Equal(ArticleItemEventType.OpeningBalance, balance.ArticleItemEventType);
        Assert.Equal(ArticleGuid, balance.ArticleGuid);
        Assert.Null(balance.ItemGuid);
        Assert.Null(balance.FromItemContainerGuid);
        Assert.Equal(ContainerGuid, balance.ToItemContainerGuid);
        Assert.Equal(6.5, balance.Quantity.Value);
        Assert.Equal(Cutoff, balance.OccurredAt);
        Assert.Equal(FargoCoreWellKnowGuids.SystemActorGuid, balance.ActorGuid);
        Assert.Equal(EventType.Item, balance.EventType);
    }

    [Fact]
    public void NegativeNet_LeavesTheContainer_SoTheSumStaysExact()
    {
        var balance = ArticleItemEvent.NewOpeningBalanceEvent(ArticleGuid, ContainerGuid, -2, Cutoff);

        Assert.Equal(ContainerGuid, balance.FromItemContainerGuid);
        Assert.Null(balance.ToItemContainerGuid);
        Assert.Equal(2, balance.Quantity.Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ZeroOrNonFiniteNet_IsRejected(double net)
    {
        Assert.Throws<FargoCoreException>(
            () => ArticleItemEvent.NewOpeningBalanceEvent(ArticleGuid, ContainerGuid, net, Cutoff));
    }
}

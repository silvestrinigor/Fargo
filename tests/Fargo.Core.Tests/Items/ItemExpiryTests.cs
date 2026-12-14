using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;

namespace Fargo.Core.Tests.Items;

public class ItemExpiryTests
{
    private static readonly DateTimeOffset Produced = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    private static Article Milk(TimeSpan? shelfLife)
    {
        var article = Article.NewArticle(new Name("Milk"));
        article.ShelfLife = shelfLife;

        return article;
    }

    [Fact]
    public void AnItem_ExpiresAtItsProductionDatePlusTheShelfLife()
    {
        var item = Item.CreateItem(Milk(TimeSpan.FromDays(10)), Produced);

        Assert.Equal(Produced, item.ProducedAt);
        Assert.Equal(Produced.AddDays(10), item.ExpiresAt);
    }

    [Fact]
    public void AnItem_WithoutAProductionDate_DoesNotExpire()
    {
        var item = Item.CreateItem(Milk(TimeSpan.FromDays(10)));

        Assert.Null(item.ProducedAt);
        Assert.Null(item.ExpiresAt);
    }

    [Fact]
    public void AnItem_OfAnArticleWithoutAShelfLife_DoesNotExpire()
    {
        var item = Item.CreateItem(Milk(null), Produced);

        Assert.Equal(Produced, item.ProducedAt);
        Assert.Null(item.ExpiresAt);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void ExpirationOf_NeedsBothTheDateAndTheShelfLife(bool hasDate, bool hasShelfLife, bool expires)
    {
        var result = Item.ExpirationOf(hasDate ? Produced : null, hasShelfLife ? TimeSpan.FromHours(36) : null);

        Assert.Equal(expires, result is not null);

        if (expires)
        {
            Assert.Equal(Produced.AddHours(36), result);
        }
    }

    [Fact]
    public void MarkExpiredNotified_KeepsTheFirstInstant()
    {
        var item = Item.CreateItem(Milk(TimeSpan.FromDays(1)), Produced);

        item.MarkExpiredNotified(Produced.AddDays(2));

        item.MarkExpiredNotified(Produced.AddDays(5));

        Assert.Equal(Produced.AddDays(2), item.ExpiredNotifiedAt);
    }

    [Fact]
    public void TheCreationEvent_CarriesTheProductionDate_AndOtherEventsDoNot()
    {
        var item = Item.CreateItem(Milk(TimeSpan.FromDays(1)), Produced);
        var actor = Guid.NewGuid();

        Assert.Equal(Produced, ArticleItemEvent.NewItemCreatedEvent(item, Produced.AddDays(30), actor).ProducedAt);
        Assert.Null(ArticleItemEvent.NewItemCreatedEvent(Item.CreateItem(Milk(null)), Produced, actor).ProducedAt);
        Assert.Null(ArticleItemEvent.NewItemDeletedEvent(item, Produced, actor).ProducedAt);
    }

    [Fact]
    public void TheExpiredEvent_HasNoContainers_AndTheSystemActor()
    {
        var item = Item.CreateItem(Milk(TimeSpan.FromDays(1)), Produced);

        var expired = ItemEvent.NewExpiredEvent(item, Produced.AddDays(1), whileLost: false, insideLostContainer: false);

        Assert.Equal(ItemEventType.Expired, expired.ItemEventType);
        Assert.Equal(item.Guid, expired.ItemGuid);
        Assert.Null(expired.FromItemContainerGuid);
        Assert.Null(expired.ToItemContainerGuid);
        Assert.Equal(Produced.AddDays(1), expired.OccurredAt);
        Assert.Equal(FargoCoreWellKnowGuids.SystemActorGuid, expired.ActorGuid);
    }
}

using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using UnitsNet;

namespace Fargo.Core.Tests.Events;

public class ItemEventTests
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static Item Container() => Item.CreateItem(Article.NewArticleContainer(new Name("Shelf"), Mass.FromKilograms(10)));

    [Fact]
    public void NewCapacityChangedEvent_ShouldRecordTheContainerTheBandsTheMassesAndTheActor()
    {
        var shelf = Container();

        var evt = ItemEvent.NewCapacityChangedEvent(
            shelf, CapacityBand.Half, CapacityBand.High, Mass.FromKilograms(8.5), Mass.FromKilograms(10), Instant,
            FargoCoreWellKnowGuids.SystemActorGuid);

        Assert.Equal(shelf.Guid, evt.ItemGuid);
        Assert.Equal(EventType.Container, evt.EventType);
        Assert.Equal(ItemEventType.CapacityChanged, evt.ItemEventType);
        Assert.Equal(CapacityBand.Half, evt.PreviousBand);
        Assert.Equal(CapacityBand.High, evt.NewBand);
        Assert.Equal(Mass.FromKilograms(8.5), evt.UsedMass);
        Assert.Equal(Mass.FromKilograms(10), evt.MaxMass);
        Assert.Equal(FargoCoreWellKnowGuids.SystemActorGuid, evt.ActorGuid);
        Assert.Equal(Instant, evt.OccurredAt);
    }

    [Fact]
    public void NewPartitionsChangedEvent_ShouldRecordTheItemAndTheActorWithoutBandsOrMasses()
    {
        var tool = Item.CreateItem(Article.NewArticle(new Name("Tool")));
        var actor = Guid.NewGuid();

        var evt = ItemEvent.NewPartitionsChangedEvent(tool, Instant, actor);

        Assert.Equal(tool.Guid, evt.ItemGuid);
        Assert.Equal(EventType.Container, evt.EventType);
        Assert.Equal(ItemEventType.PartitionsChanged, evt.ItemEventType);
        Assert.Null(evt.PreviousBand);
        Assert.Null(evt.NewBand);
        Assert.Null(evt.UsedMass);
        Assert.Null(evt.MaxMass);
        Assert.Equal(actor, evt.ActorGuid);
        Assert.Equal(Instant, evt.OccurredAt);
    }

    [Fact]
    public void NewCapacityChangedEvent_ShouldRejectANonChange()
    {
        Assert.Throws<ArgumentException>(() => ItemEvent.NewCapacityChangedEvent(
            Container(), CapacityBand.High, CapacityBand.High, Mass.FromKilograms(8), Mass.FromKilograms(10), Instant, Guid.NewGuid()));
    }

    [Fact]
    public void NewCapacityChangedEvent_ShouldRejectAMassInAnUndefinedUnit()
    {
        Assert.ThrowsAny<FargoCoreException>(() => ItemEvent.NewCapacityChangedEvent(
            Container(), CapacityBand.None, CapacityBand.Half, Mass.FromShortTons(1), Mass.FromKilograms(10), Instant, Guid.NewGuid()));
    }
}

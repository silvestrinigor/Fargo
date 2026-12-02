using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using UnitsNet;

namespace Fargo.Core.Tests.Events;

public class ContainerEventTests
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static Item Container() => Item.CreateItem(Article.NewArticleContainer(new Name("Shelf"), Mass.FromKilograms(10)));

    [Fact]
    public void NewCapacityChangedEvent_ShouldRecordTheContainerTheBandsTheMassesAndTheActor()
    {
        var shelf = Container();

        var evt = ContainerEvent.NewCapacityChangedEvent(
            shelf, CapacityBand.Half, CapacityBand.High, Mass.FromKilograms(8.5), Mass.FromKilograms(10), Instant,
            FargoCoreWellKnowGuids.SystemActorGuid);

        Assert.Equal(shelf.Guid, evt.ContainerGuid);
        Assert.Equal(EventType.Container, evt.EventType);
        Assert.Equal(ContainerEventType.CapacityChanged, evt.ContainerEventType);
        Assert.Equal(CapacityBand.Half, evt.PreviousBand);
        Assert.Equal(CapacityBand.High, evt.NewBand);
        Assert.Equal(Mass.FromKilograms(8.5), evt.UsedMass);
        Assert.Equal(Mass.FromKilograms(10), evt.MaxMass);
        Assert.Equal(FargoCoreWellKnowGuids.SystemActorGuid, evt.ActorGuid);
        Assert.Equal(Instant, evt.OccurredAt);
    }

    [Fact]
    public void NewCapacityChangedEvent_ShouldRejectANonChange()
    {
        Assert.Throws<ArgumentException>(() => ContainerEvent.NewCapacityChangedEvent(
            Container(), CapacityBand.High, CapacityBand.High, Mass.FromKilograms(8), Mass.FromKilograms(10), Instant, Guid.NewGuid()));
    }

    [Fact]
    public void NewCapacityChangedEvent_ShouldRejectAMassInAnUndefinedUnit()
    {
        Assert.Throws<FargoCoreException>(() => ContainerEvent.NewCapacityChangedEvent(
            Container(), CapacityBand.None, CapacityBand.Half, Mass.FromShortTons(1), Mass.FromKilograms(10), Instant, Guid.NewGuid()));
    }
}
using Fargo.Application.Commands.Items;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using UnitsNet;

namespace Fargo.Application.Tests.Items;

public class ContainerMetricsCommandHandlerTests
{
    private readonly IContainerMetricsRepository repository = Substitute.For<IContainerMetricsRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IItemEventRepository eventRepository = Substitute.For<IItemEventRepository>();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero));

    private RecalculateContainerMetricsCommandHandler Recalculator() => new(repository, itemRepository, eventRepository, clock);

    private static Item Shelf(double maxKilograms) => Item.CreateItem(Article.NewArticleContainer(new Name("Shelf"), Mass.FromKilograms(maxKilograms)));

    /// <summary>
    /// A shelf with a 10 kg maximum that holds <paramref name="kilograms"/> now and was last reported in
    /// <paramref name="reported"/>, in the queue to be recalculated.
    /// </summary>
    private Item MarkedShelf(double kilograms, CapacityBand? reported, double maxKilograms = 10)
    {
        var shelf = Shelf(maxKilograms);

        Holds(shelf, kilograms, reported);

        repository.TakeMarkedContainersAsync(500, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([shelf.Guid]));

        return shelf;
    }

    private void Holds(Item shelf, double kilograms, CapacityBand? reported, double? maxKilograms = 10)
    {
        repository.GetCapacityStatesAsync(Arg.Is<IReadOnlyCollection<Guid>>(g => g != null && g.Contains(shelf.Guid)), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<ContainerCapacityState>>(
                [new ContainerCapacityState(shelf.Guid, maxKilograms is { } max ? Mass.FromKilograms(max) : null, reported)]));

        itemRepository.GetContainerContentsAsync(shelf.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ContainerContents?>(
                new ContainerContents(new ContentsMass(Mass.FromKilograms(kilograms), 0), ContentsVolume.Zero, clock.GetUtcNow())));

        itemRepository.GetByGuidAsync(shelf.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(shelf));
    }

    [Fact]
    public async Task Recalculating_WithNothingMarked_DoesNothing()
    {
        repository.TakeMarkedContainersAsync(500, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([]));

        Assert.Equal(0, await Recalculator().HandleAsync(new RecalculateContainerMetricsCommand(500)));

        await repository.DidNotReceiveWithAnyArgs().RecalculateAsync(default!, default);
    }

    [Fact]
    public async Task Recalculating_RejectsABatchSizeThatIsNotPositive()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => Recalculator().HandleAsync(new RecalculateContainerMetricsCommand(0)));
    }

    [Fact]
    public async Task Recalculating_RecalculatesTheMarkedContainers_AndReturnsHowManyWereTaken()
    {
        var shelf = MarkedShelf(1, CapacityBand.None);

        var count = await Recalculator().HandleAsync(new RecalculateContainerMetricsCommand(500));

        Assert.Equal(1, count);
        await repository.Received(1).RecalculateAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(g => g != null && g.Single() == shelf.Guid), clock.GetUtcNow(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ChangingBand_RecordsACapacityEvent_ByTheSystemActor_AndStoresTheBand()
    {
        var shelf = MarkedShelf(8.5, CapacityBand.Half);

        await Recalculator().HandleAsync(new RecalculateContainerMetricsCommand(500));

        eventRepository.Received(1).Add(Arg.Is<ItemEvent>(e => e != null &&
            e.ItemGuid == shelf.Guid
            && e.PreviousBand == CapacityBand.Half
            && e.NewBand == CapacityBand.High
            && e.UsedMass!.Value.Kilograms == 8.5
            && e.MaxMass!.Value.Kilograms == 10
            && e.ActorGuid == FargoCoreWellKnowGuids.SystemActorGuid
            && e.OccurredAt == clock.GetUtcNow()));
        await repository.Received(1).SetReportedBandsAsync(
            Arg.Is<IReadOnlyDictionary<Guid, CapacityBand>>(b => b != null && b[shelf.Guid] == CapacityBand.High), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TheUsedMass_IsInTheUnitOfTheMaximum()
    {
        var shelf = Item.CreateItem(Article.NewArticleContainer(new Name("Shelf"), Mass.FromPounds(100)));
        repository.TakeMarkedContainersAsync(500, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([shelf.Guid]));
        repository.GetCapacityStatesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<ContainerCapacityState>>(
                [new ContainerCapacityState(shelf.Guid, Mass.FromPounds(100), CapacityBand.None)]));
        itemRepository.GetContainerContentsAsync(shelf.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ContainerContents?>(
                new ContainerContents(new ContentsMass(Mass.FromPounds(60).ToUnit(UnitsNet.Units.MassUnit.Kilogram), 0), ContentsVolume.Zero, clock.GetUtcNow())));
        itemRepository.GetByGuidAsync(shelf.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(shelf));

        await Recalculator().HandleAsync(new RecalculateContainerMetricsCommand(500));

        eventRepository.Received(1).Add(Arg.Is<ItemEvent>(e => e != null && e.UsedMass!.Value.Unit == UnitsNet.Units.MassUnit.Pound
            && Math.Abs(e.UsedMass!.Value.Pounds - 60) < 1e-6));
    }

    [Fact]
    public async Task StayingInTheBand_RecordsNothing()
    {
        MarkedShelf(8.5, CapacityBand.High);

        await Recalculator().HandleAsync(new RecalculateContainerMetricsCommand(500));

        eventRepository.DidNotReceiveWithAnyArgs().Add(default!);

        await repository.DidNotReceiveWithAnyArgs().SetReportedBandsAsync(default!);
    }

    [Theory]
    [InlineData(7.9, CapacityBand.High)]
    [InlineData(7.8, CapacityBand.High)]
    public async Task FallingJustBelowAThreshold_RecordsNothing_UntilTwoPointsBelow(double kilograms, CapacityBand reported)
    {
        MarkedShelf(kilograms, reported);

        await Recalculator().HandleAsync(new RecalculateContainerMetricsCommand(500));

        eventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task FallingTwoPointsBelowAThreshold_RecordsTheLowerBand()
    {
        MarkedShelf(7.7, CapacityBand.High);

        await Recalculator().HandleAsync(new RecalculateContainerMetricsCommand(500));

        eventRepository.Received(1).Add(Arg.Is<ItemEvent>(e => e != null && e.PreviousBand == CapacityBand.High && e.NewBand == CapacityBand.Half));
    }

    [Fact]
    public async Task AContainerWithoutAFigureYet_StartsInItsBand_WithoutAnEvent()
    {
        var shelf = MarkedShelf(9.5, reported: null);

        await Recalculator().HandleAsync(new RecalculateContainerMetricsCommand(500));

        eventRepository.DidNotReceiveWithAnyArgs().Add(default!);
        await repository.Received(1).SetReportedBandsAsync(
            Arg.Is<IReadOnlyDictionary<Guid, CapacityBand>>(b => b != null && b[shelf.Guid] == CapacityBand.Critical), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AContainerWithoutAMaximum_RecordsNothing_AndForgetsAStaleBandSilently()
    {
        var shelf = Shelf(10);
        Holds(shelf, 9, CapacityBand.High, maxKilograms: null);
        repository.TakeMarkedContainersAsync(500, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([shelf.Guid]));

        await Recalculator().HandleAsync(new RecalculateContainerMetricsCommand(500));

        eventRepository.DidNotReceiveWithAnyArgs().Add(default!);

        await itemRepository.DidNotReceiveWithAnyArgs().GetContainerContentsAsync(default, default);
        await repository.Received(1).SetReportedBandsAsync(
            Arg.Is<IReadOnlyDictionary<Guid, CapacityBand>>(b => b != null && b[shelf.Guid] == CapacityBand.None), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AContainerDeletedMeanwhile_IsSkipped()
    {
        var shelf = MarkedShelf(9, CapacityBand.None);
        itemRepository.GetContainerContentsAsync(shelf.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ContainerContents?>(null));

        await Recalculator().HandleAsync(new RecalculateContainerMetricsCommand(500));

        eventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task TheContainersThatHoldAChangedOne_AreCheckedToo()
    {
        var crate = Item.CreateItem(Article.NewArticleContainer(new Name("Crate")));
        var shelf = Shelf(10);
        repository.TakeMarkedContainersAsync(500, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([crate.Guid]));
        repository.GetCapacityStatesAsync(Arg.Is<IReadOnlyCollection<Guid>>(g => g != null && g.Contains(crate.Guid)), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<ContainerCapacityState>>([new ContainerCapacityState(crate.Guid, null, CapacityBand.None)]));
        repository.RecalculateAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([crate.Guid]));
        repository.GetAncestorsWithMaxMassAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(g => g != null && g.Single() == crate.Guid),
                RecalculateContainerMetricsCommandHandler.MaxAncestorDepth,
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([shelf.Guid]));
        repository.GetCapacityStatesAsync(Arg.Is<IReadOnlyCollection<Guid>>(g => g != null && g.Contains(shelf.Guid)), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<ContainerCapacityState>>([new ContainerCapacityState(shelf.Guid, Mass.FromKilograms(10), CapacityBand.None)]));
        itemRepository.GetContainerContentsAsync(shelf.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ContainerContents?>(new ContainerContents(new ContentsMass(Mass.FromKilograms(6), 0), ContentsVolume.Zero, clock.GetUtcNow())));
        itemRepository.GetByGuidAsync(shelf.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(shelf));

        await Recalculator().HandleAsync(new RecalculateContainerMetricsCommand(500));

        eventRepository.Received(1).Add(Arg.Is<ItemEvent>(e => e != null && e.ItemGuid == shelf.Guid && e.NewBand == CapacityBand.Half));
    }

    [Fact]
    public async Task Reconciling_WalksEveryContainerInBatches_ByTheLastGuidOfEachBatch()
    {
        Guid[] first = [Guid.NewGuid(), Guid.NewGuid()];
        Guid[] second = [Guid.NewGuid()];
        repository.GetContainerGuidsAfterAsync(null, 2, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>(first));
        repository.GetContainerGuidsAfterAsync(first[1], 2, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>(second));
        repository.GetContainerGuidsAfterAsync(second[0], 2, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([]));
        repository.RecalculateAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([]));

        var count = await new ReconcileContainerMetricsCommandHandler(repository, clock)
            .HandleAsync(new ReconcileContainerMetricsCommand(2));

        Assert.Equal(3, count);
        await repository.Received(1).RecalculateAsync(first, clock.GetUtcNow(), Arg.Any<CancellationToken>());

        await repository.Received(1).RecalculateAsync(second, clock.GetUtcNow(), Arg.Any<CancellationToken>());

        await repository.DidNotReceiveWithAnyArgs().MarkContainersAsync(default!);
    }

    [Fact]
    public async Task Reconciling_MarksTheContainersWhoseFigureItRepaired_ForTheirBandToBeChecked()
    {
        Guid[] batch = [Guid.NewGuid(), Guid.NewGuid()];
        repository.GetContainerGuidsAfterAsync(null, 10, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>(batch));
        repository.GetContainerGuidsAfterAsync(batch[1], 10, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([]));
        repository.RecalculateAsync(batch, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([batch[0]]));

        await new ReconcileContainerMetricsCommandHandler(repository, clock).HandleAsync(new ReconcileContainerMetricsCommand(10));

        await repository.Received(1).MarkContainersAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(g => g != null && g.Single() == batch[0]), Arg.Any<CancellationToken>());
    }
}

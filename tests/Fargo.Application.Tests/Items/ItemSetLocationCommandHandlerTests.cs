using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Tests.Common;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using NSubstitute;
using UnitsNet;

namespace Fargo.Application.Tests.Items;

public class ItemSetLocationCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IItemEventRepository itemEventRepository = Substitute.For<IItemEventRepository>();
    private readonly IStockEventRepository stockEventRepository = Substitute.For<IStockEventRepository>();
    private readonly TestCurrentActor currentActor = new();

    private ItemSetLocationCommandHandler CreateHandler()
        => new(
            new ItemService(itemRepository),
            ActorTestFactory.Resolver(userRepository),
            itemRepository,
            itemEventRepository,
            stockEventRepository,
            currentActor,
            TimeProvider.System);

    private static Item NewItem()
        => Item.CreateItem(Article.NewArticle(new Name("Widget")));

    private static Item NewContainer(string name)
        => Item.CreateItem(Article.NewArticleContainer(new Name(name)));

    private void Existing(Item item)
        => itemRepository.GetByGuidAsync(item.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(item));

    [Fact]
    public async Task HandleAsync_WhenValid_ShouldPlaceItemInContainer()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem]);
        var item = NewItem();
        Existing(item);
        var parentContainer = NewContainer("Box");
        Existing(parentContainer);
        itemRepository.GetContainedDescendantGuidsAsync(item.Guid, false, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([]));

        await CreateHandler().HandleAsync(new ItemSetLocationCommand(item.Guid, parentContainer.Guid));

        Assert.Equal(parentContainer.Guid, item.ParentItemContainerGuid);
        var moved = Assert.Single(itemEventRepository.AddedEvents());
        Assert.Equal(ItemEventType.Moved, moved.ItemEventType);
        Assert.Equal(item.Guid, moved.ItemGuid);
        Assert.Null(moved.FromItemContainerGuid);
        Assert.Equal(parentContainer.Guid, moved.ToItemContainerGuid);

        var added = Assert.Single(stockEventRepository.AddedEvents());
        Assert.Equal(StockEventType.StockAdded, added.StockEventType);
        Assert.Equal(parentContainer.Guid, added.ContainerGuid);
        Assert.Equal(item.ArticleGuid, added.ArticleGuid);
        Assert.NotNull(moved.CorrelationGuid);
        Assert.Equal(moved.CorrelationGuid, added.CorrelationGuid);
    }

    [Fact]
    public async Task HandleAsync_WhenMovedBetweenContainers_ShouldRecordStockMovedToAndFromWithOneCorrelation()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem]);
        var item = NewItem();
        Existing(item);
        var origin = NewContainer("Origin");
        item.PlaceInsideContainer(origin);
        var destination = NewContainer("Destination");
        Existing(destination);

        await CreateHandler().HandleAsync(new ItemSetLocationCommand(item.Guid, destination.Guid));

        var moved = Assert.Single(itemEventRepository.AddedEvents());
        Assert.Equal(ItemEventType.Moved, moved.ItemEventType);

        var stockEvents = stockEventRepository.AddedEvents();
        var movedTo = Assert.Single(stockEvents, e => e.StockEventType == StockEventType.StockMovedTo);
        var movedFrom = Assert.Single(stockEvents, e => e.StockEventType == StockEventType.StockMovedFrom);

        Assert.Equal(origin.Guid, moved.FromItemContainerGuid);
        Assert.Equal(origin.Guid, movedTo.ContainerGuid);
        Assert.Equal(destination.Guid, movedFrom.ContainerGuid);
        Assert.NotNull(moved.CorrelationGuid);
        Assert.All(stockEvents, e => Assert.Equal(moved.CorrelationGuid, e.CorrelationGuid));
    }

    [Fact]
    public async Task HandleAsync_WhenMovingALostItem_ShouldStillRecordTheContainerStockEvents()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem]);
        var item = NewItem();
        Existing(item);
        var origin = NewContainer("Origin");
        item.PlaceInsideContainer(origin);
        item.MarkLost();
        var destination = NewContainer("Destination");
        Existing(destination);

        await CreateHandler().HandleAsync(new ItemSetLocationCommand(item.Guid, destination.Guid));

        var events = stockEventRepository.AddedEvents();
        Assert.Contains(events, e => e.StockEventType == StockEventType.StockMovedTo && e.ContainerGuid == origin.Guid);
        Assert.Contains(events, e => e.StockEventType == StockEventType.StockMovedFrom && e.ContainerGuid == destination.Guid);
    }

    [Fact]
    public async Task HandleAsync_WhenAlreadyInTheContainer_ShouldDoNothing()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem]);
        var item = NewItem();
        Existing(item);
        var parentContainer = NewContainer("Box");
        Existing(parentContainer);

        item.PlaceInsideContainer(parentContainer);

        await CreateHandler().HandleAsync(new ItemSetLocationCommand(item.Guid, parentContainer.Guid));

        Assert.Equal(parentContainer.Guid, item.ParentItemContainerGuid);
        itemEventRepository.DidNotReceive().Add(Arg.Any<ItemEvent>());

        await itemRepository.DidNotReceive().AcquireContainmentLockAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenMovingContainer_ShouldTakeContainmentLock()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem]);
        var item = NewContainer("Crate");
        Existing(item);
        var parentContainer = NewContainer("Box");
        Existing(parentContainer);
        itemRepository.GetContainedDescendantGuidsAsync(item.Guid, false, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([]));

        await CreateHandler().HandleAsync(new ItemSetLocationCommand(item.Guid, parentContainer.Guid));

        await itemRepository.Received(1).AcquireContainmentLockAsync(Arg.Any<CancellationToken>());
        Assert.Equal(parentContainer.Guid, item.ParentItemContainerGuid);
    }

    [Fact]
    public async Task HandleAsync_WhenActorOnlyHasEditItem_ShouldThrowPermissionDenied()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditItem]);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemSetLocationCommand(Guid.NewGuid(), Guid.NewGuid())));
    }

    [Fact]
    public async Task HandleAsync_WhenActorNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureMissingActor(userRepository, currentActor.Guid);

        await Assert.ThrowsAsync<ActorNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemSetLocationCommand(Guid.NewGuid(), Guid.NewGuid())));
    }

    [Fact]
    public async Task HandleAsync_WhenItemNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem]);
        var missing = Guid.NewGuid();
        itemRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemSetLocationCommand(missing, Guid.NewGuid())));
    }

    [Fact]
    public async Task HandleAsync_WhenDestinationNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem]);
        var item = NewItem();
        Existing(item);
        var missing = Guid.NewGuid();
        itemRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemSetLocationCommand(item.Guid, missing)));
    }

    [Fact]
    public async Task HandleAsync_WhenActorHasNoPartitionAccess_ShouldThrowAccessDenied()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, [ActionType.MoveItem], partitionAccesses: [Guid.NewGuid()]);
        var item = NewItem();
        Existing(item);

        await Assert.ThrowsAsync<ActorAccessDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemSetLocationCommand(item.Guid, Guid.NewGuid())));
    }

    [Fact]
    public async Task HandleAsync_WhenParentContainerWouldCreateCircularHierarchy_ShouldThrowDomainException()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem]);
        var item = NewContainer("Crate");
        Existing(item);
        var parentContainer = NewContainer("Box");
        Existing(parentContainer);

        // Parent appears among the item's descendants -> circular assignment.
        itemRepository.GetContainedDescendantGuidsAsync(item.Guid, false, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([parentContainer.Guid]));

        await Assert.ThrowsAnyAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(new ItemSetLocationCommand(item.Guid, parentContainer.Guid)));

        Assert.Null(item.ParentItemContainerGuid);
    }

    [Fact]
    public async Task HandleAsync_WithEnforceMaxMass_ShouldWeighAMovedContainerWithItsContents()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem]);
        var crate = Item.CreateItem(Article.NewArticleContainer(new Name("Crate")));
        crate.Article.SetMetrics(Mass.FromKilograms(1), null, null, null);

        Existing(crate);
        var shelf = Item.CreateItem(Article.NewArticleContainer(new Name("Shelf"), Mass.FromKilograms(10)));
        Existing(shelf);
        itemRepository.GetContainedDescendantGuidsAsync(crate.Guid, false, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([]));
        itemRepository.GetContentsMassAsync(crate.Guid, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsMass(Mass.FromKilograms(9.5), 0)));
        itemRepository.GetContentsMassAsync(shelf.Guid, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ContentsMass.Zero));

        // 1 kg of crate plus 9.5 kg inside it is more than the 10 kg shelf.
        await Assert.ThrowsAnyAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(new ItemSetLocationCommand(crate.Guid, shelf.Guid, EnforceMaxMass: true)));

        Assert.Null(crate.ParentItemContainerGuid);
        itemEventRepository.DidNotReceive().Add(Arg.Any<ItemEvent>());

        // Without the flag the same move is allowed.
        await CreateHandler().HandleAsync(new ItemSetLocationCommand(crate.Guid, shelf.Guid));

        Assert.Equal(shelf.Guid, crate.ParentItemContainerGuid);
    }

    [Fact]
    public async Task HandleAsync_WithEnforceMaxVolume_ShouldTakeTheVolumeOfAMovedContainerAlone()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem]);
        var crate = Item.CreateItem(Article.NewArticleContainer(new Name("Crate")));
        crate.Article.SetMetrics(null, Length.FromMeters(1), Length.FromMeters(2), Length.FromMeters(1));

        Existing(crate);
        var floor = Item.CreateItem(Article.NewArticleContainer(new Name("Floor"), maxVolume: Volume.FromCubicMeters(5)));
        Existing(floor);
        itemRepository.GetContainedDescendantGuidsAsync(crate.Guid, false, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([]));
        itemRepository.GetDirectContentsVolumeAsync(floor.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsVolume(Volume.FromCubicMeters(3.5), 0)));

        // 2 m3 on top of 3.5 m3 is over 5 m3; what is inside the crate does not matter.
        await Assert.ThrowsAnyAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(new ItemSetLocationCommand(crate.Guid, floor.Guid, EnforceMaxVolume: true)));

        Assert.Null(crate.ParentItemContainerGuid);
        itemEventRepository.DidNotReceive().Add(Arg.Any<ItemEvent>());

        await itemRepository.DidNotReceiveWithAnyArgs().GetContentsMassAsync(default, default);

        await CreateHandler().HandleAsync(new ItemSetLocationCommand(crate.Guid, floor.Guid));

        Assert.Equal(floor.Guid, crate.ParentItemContainerGuid);
    }
}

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

namespace Fargo.Application.Tests.Items;

public class ItemDeleteCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IStockEventRepository stockEventRepository = Substitute.For<IStockEventRepository>();
    private readonly TestCurrentActor currentActor = new();

    private ItemDeleteCommandHandler CreateHandler()
        => new(
            ActorTestFactory.Resolver(userRepository),
            itemRepository,
            stockEventRepository,
            currentActor,
            TimeProvider.System);

    private static Item NewItem()
        => Item.CreateItem(Article.NewArticle(new Name("Widget")));

    private void Existing(Item item)
        => itemRepository.GetByGuidAsync(item.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(item));

    [Fact]
    public async Task HandleAsync_WhenItemIsLoose_ShouldRemoveItAndRecordNoStockEvent()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.DeleteItem]);
        var item = NewItem();
        Existing(item);

        await CreateHandler().HandleAsync(new ItemDeleteCommand(item.Guid));

        itemRepository.Received(1).Remove(item);
        Assert.Empty(stockEventRepository.AddedEvents());
    }

    [Fact]
    public async Task HandleAsync_WhenItemHasAParent_ShouldRecordStockRemovedOfTheParent()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.DeleteItem]);
        var box = Item.CreateItem(Article.NewArticleContainer(new Name("Box")));
        var item = NewItem();
        item.PlaceInsideContainer(box);
        Existing(item);

        await CreateHandler().HandleAsync(new ItemDeleteCommand(item.Guid));

        itemRepository.Received(1).Remove(item);
        var removed = Assert.Single(stockEventRepository.AddedEvents());
        Assert.Equal(StockEventType.StockRemoved, removed.StockEventType);
        Assert.Equal(box.Guid, removed.ContainerGuid);
        Assert.Equal(item.ArticleGuid, removed.ArticleGuid);
        Assert.Equal(StockEffect.Decrease, removed.StockEffect);
    }

    [Fact]
    public async Task HandleAsync_WhenItemIsLostInAParent_ShouldStillRecordStockRemovedOfTheParent()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.DeleteItem]);
        var box = Item.CreateItem(Article.NewArticleContainer(new Name("Box")));
        var item = NewItem();
        item.PlaceInsideContainer(box);
        item.MarkLost();
        Existing(item);

        await CreateHandler().HandleAsync(new ItemDeleteCommand(item.Guid));

        var removed = Assert.Single(stockEventRepository.AddedEvents());
        Assert.Equal(StockEventType.StockRemoved, removed.StockEventType);
        Assert.Equal(box.Guid, removed.ContainerGuid);
    }

    [Fact]
    public async Task HandleAsync_WhenItemIsAContainer_ShouldRemoveEachContainedItem_AndRecordTheStockRemovalOfItsOwnParent()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.DeleteItem]);
        var shelf = Item.CreateItem(Article.NewArticleContainer(new Name("Shelf")));
        var container = Item.CreateItem(Article.NewArticleContainer(new Name("Box")));
        container.PlaceInsideContainer(shelf);
        Existing(container);
        var inner = NewItem();
        inner.PlaceInsideContainer(container);
        var contained = new ContainedItem(inner.Guid, inner.ArticleGuid, container.Guid, ItemStatus.Active);
        itemRepository.GetContainedItemsAsync(container.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<ContainedItem>>([contained]));
        itemRepository.GetManyByGuidsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(g => g != null && g.Single() == inner.Guid), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Item>>([inner]));

        await CreateHandler().HandleAsync(new ItemDeleteCommand(container.Guid));

        itemRepository.Received(1).Remove(inner);
        itemRepository.Received(1).Remove(container);

        var removed = Assert.Single(stockEventRepository.AddedEvents());
        Assert.Equal(StockEventType.StockRemoved, removed.StockEventType);
        Assert.Equal(shelf.Guid, removed.ContainerGuid);
        Assert.Equal(container.ArticleGuid, removed.ArticleGuid);
    }
    [Fact]
    public async Task HandleAsync_WhenItemIsConsumed_ShouldThrowAndDeleteNothing()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.DeleteItem]);
        var box = Item.CreateItem(Article.NewArticleContainer(new Name("Box")));
        var component = NewItem();
        component.PlaceInsideContainer(box);
        component.Consume(Item.CreateItem(Article.NewArticleKit(
            new Name("Kit"), [(Article.NewArticle(new Name("Part")), UnitsNet.Scalar.FromAmount(1))])));
        itemRepository.GetByGuidAsync(component.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(component));

        await Assert.ThrowsAnyAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(new ItemDeleteCommand(component.Guid)));

        itemRepository.DidNotReceive().Remove(Arg.Any<Item>());
        stockEventRepository.DidNotReceive().Add(Arg.Any<StockEvent>());
    }

    [Fact]
    public async Task HandleAsync_WhenActorNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureMissingActor(userRepository, currentActor.Guid);

        await Assert.ThrowsAsync<ActorNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemDeleteCommand(Guid.NewGuid())));
    }

    [Fact]
    public async Task HandleAsync_WhenPermissionDenied_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemDeleteCommand(Guid.NewGuid())));
    }

    [Fact]
    public async Task HandleAsync_WhenItemNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.DeleteItem]);
        var missing = Guid.NewGuid();
        itemRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemDeleteCommand(missing)));
    }
}

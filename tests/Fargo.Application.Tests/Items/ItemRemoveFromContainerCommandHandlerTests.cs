using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using NSubstitute;

namespace Fargo.Application.Tests.Items;

public class ItemRemoveFromContainerCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IItemEventRepository itemEventRepository = Substitute.For<IItemEventRepository>();
    private readonly IStockEventRepository stockEventRepository = Substitute.For<IStockEventRepository>();
    private readonly TestCurrentActor currentActor = new();

    private ItemRemoveFromContainerCommandHandler CreateHandler()
        => new(
            ActorTestFactory.Resolver(userRepository),
            itemRepository,
            itemEventRepository,
            stockEventRepository,
            currentActor,
            TimeProvider.System);

    private static Item NewItem()
        => Item.CreateItem(Article.NewArticle(new Name("Widget")));

    private void Existing(Item item)
        => itemRepository.GetByGuidAsync(item.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(item));

    [Fact]
    public async Task HandleAsync_WhenInContainer_ShouldClearParent()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem]);
        var item = NewItem();
        Existing(item);
        var box = Item.CreateItem(Article.NewArticleContainer(new Name("Box")));
        item.PlaceInsideContainer(box);

        await CreateHandler().HandleAsync(new ItemRemoveFromContainerCommand(item.Guid));

        Assert.Null(item.ParentItemContainerGuid);
        var moved = Assert.Single(itemEventRepository.AddedEvents());
        Assert.Equal(ItemEventType.Moved, moved.ItemEventType);
        Assert.Equal(item.Guid, moved.ItemGuid);
        Assert.Equal(box.Guid, moved.FromItemContainerGuid);
        Assert.Null(moved.ToItemContainerGuid);

        var removed = Assert.Single(stockEventRepository.AddedEvents());
        Assert.Equal(StockEventType.StockRemoved, removed.StockEventType);
        Assert.Equal(box.Guid, removed.ContainerGuid);
        Assert.Equal(item.ArticleGuid, removed.ArticleGuid);
        Assert.Equal(StockEffect.Decrease, removed.StockEffect);
        Assert.NotNull(moved.CorrelationGuid);
        Assert.Equal(moved.CorrelationGuid, removed.CorrelationGuid);
    }

    [Fact]
    public async Task HandleAsync_WhenItemIsLost_ShouldStillRecordTheStockRemoval()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem]);
        var item = NewItem();
        Existing(item);
        var box = Item.CreateItem(Article.NewArticleContainer(new Name("Box")));
        item.PlaceInsideContainer(box);
        item.MarkLost();

        await CreateHandler().HandleAsync(new ItemRemoveFromContainerCommand(item.Guid));

        var events = itemEventRepository.AddedEvents();
        Assert.Contains(events, e => e.ItemEventType == ItemEventType.Moved);
        Assert.Contains(stockEventRepository.AddedEvents(), e => e.StockEventType == StockEventType.StockRemoved && e.ContainerGuid == box.Guid);
    }

    [Fact]
    public async Task HandleAsync_WhenNotInAContainer_ShouldDoNothing()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem]);
        var item = NewItem();
        Existing(item);

        await CreateHandler().HandleAsync(new ItemRemoveFromContainerCommand(item.Guid));

        Assert.Null(item.ParentItemContainerGuid);
        itemEventRepository.DidNotReceive().Add(Arg.Any<ItemEvent>());
        stockEventRepository.DidNotReceive().Add(Arg.Any<StockEvent>());
    }

    [Fact]
    public async Task HandleAsync_WhenActorOnlyHasEditItem_ShouldThrowPermissionDenied()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditItem]);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemRemoveFromContainerCommand(Guid.NewGuid())));
    }

    [Fact]
    public async Task HandleAsync_WhenItemNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem]);
        var missing = Guid.NewGuid();
        itemRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemRemoveFromContainerCommand(missing)));
    }

    [Fact]
    public async Task HandleAsync_WhenActorHasNoPartitionAccess_ShouldThrowAccessDenied()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, [ActionType.MoveItem], partitionAccesses: [Guid.NewGuid()]);
        var item = NewItem();
        Existing(item);

        await Assert.ThrowsAsync<ActorAccessDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemRemoveFromContainerCommand(item.Guid)));
    }
}

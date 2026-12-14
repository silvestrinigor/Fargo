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
    private readonly IArticleItemEventRepository itemEventRepository = Substitute.For<IArticleItemEventRepository>();
    private readonly TestCurrentActor currentActor = new();

    private ItemDeleteCommandHandler CreateHandler()
        => new(
            ActorTestFactory.Resolver(userRepository),
            itemRepository,
            itemEventRepository,
            currentActor,
            TimeProvider.System);

    private static Item NewItem()
        => Item.CreateItem(Article.NewArticle(new Name("Widget")));

    [Fact]
    public async Task HandleAsync_WhenValid_ShouldRemoveItemAndRecordItsDeletion()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.DeleteItem]);
        var item = NewItem();
        itemRepository.GetByGuidAsync(item.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(item));

        await CreateHandler().HandleAsync(new ItemDeleteCommand(item.Guid));

        itemRepository.Received(1).Remove(item);
        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(
            e => e!.ItemGuid == item.Guid
                 && e.ArticleItemEventType == ArticleItemEventType.Removed
                 && e.ToItemContainerGuid == null));
    }

    [Fact]
    public async Task HandleAsync_WhenItemIsAContainer_ShouldRecordADeletionForEachContainedItem()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.DeleteItem]);
        var container = Item.CreateItem(Article.NewArticleContainer(new Name("Box")));
        itemRepository.GetByGuidAsync(container.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(container));
        var inner = new ContainedItem(Guid.NewGuid(), Guid.NewGuid(), container.Guid, ItemStatus.Active);
        itemRepository.GetContainedItemsAsync(container.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<ContainedItem>>([inner]));

        await CreateHandler().HandleAsync(new ItemDeleteCommand(container.Guid));

        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(
            e => e!.ItemGuid == inner.ItemGuid
                 && e.ArticleGuid == inner.ArticleGuid
                 && e.ArticleItemEventType == ArticleItemEventType.Removed
                 && e.FromItemContainerGuid == container.Guid));
        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e => e!.ItemGuid == container.Guid));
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

        await Assert.ThrowsAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(new ItemDeleteCommand(component.Guid)));

        itemRepository.DidNotReceive().Remove(Arg.Any<Item>());
        itemEventRepository.DidNotReceive().Add(Arg.Any<ArticleItemEvent>());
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

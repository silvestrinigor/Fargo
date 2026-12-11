using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using NSubstitute;
using UnitsNet.NumberExtensions.NumberToScalar;

namespace Fargo.Application.Tests.Items;

public class KitAssemblyCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IArticleRepository articleRepository = Substitute.For<IArticleRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IArticleItemEventRepository articleItemEventRepository = Substitute.For<IArticleItemEventRepository>();
    private readonly IItemEventRepository itemEventRepository = Substitute.For<IItemEventRepository>();
    private readonly IItemStockHistoryRepository stockHistoryRepository = Substitute.For<IItemStockHistoryRepository>();
    private readonly IPartitionRepository partitionRepository = Substitute.For<IPartitionRepository>();
    private readonly TestCurrentActor currentActor = new();

    private readonly Item container = Item.CreateItem(Article.NewArticleContainer(new Name("Shelf")));

    public KitAssemblyCommandHandlerTests()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.AssembleArticle]);

        itemRepository.GetByGuidAsync(container.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(container));
    }

    private ItemAssembleCommandHandler AssembleHandler()
        => new(
            new ItemService(itemRepository),
            ActorTestFactory.Resolver(userRepository),
            articleRepository,
            itemRepository,
            articleItemEventRepository,
            itemEventRepository,
            partitionRepository,
            currentActor,
            TimeProvider.System);

    private ItemDisassembleCommandHandler DisassembleHandler()
        => new(
            new ItemService(itemRepository),
            ActorTestFactory.Resolver(userRepository),
            articleRepository,
            itemRepository,
            articleItemEventRepository,
            itemEventRepository,
            currentActor,
            TimeProvider.System);

    private ArticleItemEventCreateCommandHandler EventHandler()
        => new(
            new ItemService(itemRepository),
            ActorTestFactory.Resolver(userRepository),
            articleRepository,
            itemRepository,
            articleItemEventRepository,
            stockHistoryRepository,
            currentActor,
            TimeProvider.System);

    private (Article Kit, Article Screw, Article Plate) Kit(ArticleTrackingMode mode)
    {
        var screw = Article.NewArticle(new Name("Screw"), mode);
        var plate = Article.NewArticle(new Name("Plate"), mode);
        var kit = Article.NewArticleKit(new Name("Bracket kit"), [(screw, 2.Amount()), (plate, 1.Amount())]);

        foreach (var article in new[] { kit, screw, plate })
        {
            articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Article?>(article));
        }

        return (kit, screw, plate);
    }

    private Item ComponentIn(Article article, Item parent)
    {
        var item = Item.CreateItem(article);
        item.PlaceInsideContainer(parent);

        itemRepository.GetByGuidAsync(item.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(item));

        return item;
    }

    private void Stock(Article article, double net)
        => itemRepository.GetEventNetQuantityAsync(article.Guid, container.Guid, Arg.Any<CancellationToken>()).Returns(net);

    // Entity-tracked assemble

    [Fact]
    public async Task Assemble_ShouldConsumeTheNamedComponentsIntoANewKitItemInTheirContainer()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        var components = new[] { ComponentIn(screw, container), ComponentIn(screw, container), ComponentIn(plate, container) };

        Item? kitItem = null;
        itemRepository.When(r => r.Add(Arg.Any<Item>())).Do(call => kitItem = call.Arg<Item>());

        var guid = await AssembleHandler().HandleAsync(new ItemAssembleCommand(
            new ItemAssembleDto(kit.Guid, [.. components.Select(c => c.Guid)])));

        Assert.NotNull(kitItem);
        Assert.Equal(guid, kitItem.Guid);
        Assert.Equal(kit.Guid, kitItem.ArticleGuid);
        Assert.Equal(container.Guid, kitItem.ParentItemContainerGuid);
        Assert.All(components, item =>
        {
            Assert.Equal(ItemStatus.Consumed, item.Status);
            Assert.Equal(kitItem.Guid, item.ParentItemContainerGuid);
        });
        articleItemEventRepository.Received(3).Add(Arg.Is<ArticleItemEvent>(e => e.ArticleItemEventType == ArticleItemEventType.Consumed));

        articleItemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleGuid == kit.Guid && e.ArticleItemEventType == ArticleItemEventType.Produced));
    }

    [Fact]
    public async Task Assemble_WithComponentsInDifferentContainers_ShouldThrow()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        var other = Item.CreateItem(Article.NewArticleContainer(new Name("Dock")));
        var components = new[] { ComponentIn(screw, container), ComponentIn(screw, other), ComponentIn(plate, container) };

        await Assert.ThrowsAsync<FargoApplicationException>(() => AssembleHandler().HandleAsync(new ItemAssembleCommand(
            new ItemAssembleDto(kit.Guid, [.. components.Select(c => c.Guid)]))));

        itemRepository.DidNotReceive().Add(Arg.Any<Item>());
    }

    [Fact]
    public async Task Assemble_WithTheWrongComponentCount_ShouldThrow()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        var components = new[] { ComponentIn(screw, container), ComponentIn(plate, container) };

        await Assert.ThrowsAsync<FargoApplicationException>(() => AssembleHandler().HandleAsync(new ItemAssembleCommand(
            new ItemAssembleDto(kit.Guid, [.. components.Select(c => c.Guid)]))));
    }

    [Fact]
    public async Task Assemble_WithADuplicateComponentItem_ShouldThrow()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        var oneScrew = ComponentIn(screw, container);
        var onePlate = ComponentIn(plate, container);

        await Assert.ThrowsAsync<FargoApplicationException>(() => AssembleHandler().HandleAsync(new ItemAssembleCommand(
            new ItemAssembleDto(kit.Guid, [oneScrew.Guid, oneScrew.Guid, onePlate.Guid]))));
    }

    [Fact]
    public async Task Assemble_WithAnItemThatIsNotAComponent_ShouldThrow()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        var stranger = Article.NewArticle(new Name("Washer"), ArticleTrackingMode.Entity);
        var components = new[] { ComponentIn(screw, container), ComponentIn(stranger, container), ComponentIn(plate, container) };

        await Assert.ThrowsAsync<FargoApplicationException>(() => AssembleHandler().HandleAsync(new ItemAssembleCommand(
            new ItemAssembleDto(kit.Guid, [.. components.Select(c => c.Guid)]))));
    }

    [Fact]
    public async Task Assemble_OfAnEventTrackedKit_ShouldThrow()
    {
        var (kit, _, _) = Kit(ArticleTrackingMode.Event);

        await Assert.ThrowsAsync<FargoApplicationException>(() => AssembleHandler().HandleAsync(new ItemAssembleCommand(
            new ItemAssembleDto(kit.Guid, [Guid.NewGuid()]))));
    }

    [Fact]
    public async Task Assemble_WhenPermissionDenied_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(() => AssembleHandler().HandleAsync(
            new ItemAssembleCommand(new ItemAssembleDto(Guid.NewGuid(), [Guid.NewGuid()]))));
    }

    // Entity-tracked disassemble

    [Fact]
    public async Task Disassemble_ShouldRestoreTheConsumedComponentsAndDeleteTheKitItem()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        var kitItem = Item.CreateItem(kit);
        kitItem.PlaceInsideContainer(container);
        var components = new[] { Item.CreateItem(screw), Item.CreateItem(screw), Item.CreateItem(plate) };

        foreach (var component in components)
        {
            component.Consume(kitItem);
        }

        itemRepository.GetByGuidAsync(kitItem.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(kitItem));

        itemRepository.GetConsumedComponentsAsync(kitItem.Guid, Arg.Any<CancellationToken>()).Returns(components);

        var result = await DisassembleHandler().HandleAsync(new ItemDisassembleCommand(new ItemDisassembleDto(kitItem.Guid)));

        Assert.Equal([.. components.Select(c => c.Guid)], result);
        Assert.All(components, item =>
        {
            Assert.Equal(ItemStatus.Active, item.Status);
            Assert.Equal(container.Guid, item.ParentItemContainerGuid);
        });
        itemRepository.Received(1).Remove(kitItem);

        itemRepository.DidNotReceive().Add(Arg.Any<Item>());
    }

    [Fact]
    public async Task Disassemble_OfAKitNotAssembledByFargo_ShouldCreateNewComponents()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        var kitItem = Item.CreateItem(kit);
        kitItem.PlaceInsideContainer(container);

        itemRepository.GetByGuidAsync(kitItem.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(kitItem));

        itemRepository.GetConsumedComponentsAsync(kitItem.Guid, Arg.Any<CancellationToken>()).Returns(Array.Empty<Item>());

        await DisassembleHandler().HandleAsync(new ItemDisassembleCommand(new ItemDisassembleDto(kitItem.Guid)));

        itemRepository.Received(2).Add(Arg.Is<Item>(i => i.ArticleGuid == screw.Guid && i.ParentItemContainerGuid == container.Guid));

        itemRepository.Received(1).Add(Arg.Is<Item>(i => i.ArticleGuid == plate.Guid && i.ParentItemContainerGuid == container.Guid));

        itemRepository.Received(1).Remove(kitItem);
    }

    [Fact]
    public async Task Disassemble_OfALostKitItem_ShouldThrow()
    {
        var (kit, _, _) = Kit(ArticleTrackingMode.Entity);
        var kitItem = Item.CreateItem(kit);
        kitItem.PlaceInsideContainer(container);

        kitItem.MarkLost();

        itemRepository.GetByGuidAsync(kitItem.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(kitItem));

        await Assert.ThrowsAsync<FargoApplicationException>(() => DisassembleHandler().HandleAsync(
            new ItemDisassembleCommand(new ItemDisassembleDto(kitItem.Guid))));
    }

    // Event-tracked, through the item events endpoint

    [Fact]
    public async Task EventAssemble_ShouldConsumeEachComponentAndProduceTheKit()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Event);
        Stock(screw, 10);

        Stock(plate, 5);

        await EventHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(
            kit.Guid, ArticleItemEventType.Assembled, 3.Amount(), ItemContainerGuid: container.Guid)));

        articleItemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleGuid == screw.Guid && e.ArticleItemEventType == ArticleItemEventType.Consumed && e.Quantity.Value == 6));
        articleItemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleGuid == plate.Guid && e.ArticleItemEventType == ArticleItemEventType.Consumed && e.Quantity.Value == 3));
        articleItemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleGuid == kit.Guid && e.ArticleItemEventType == ArticleItemEventType.Produced
            && e.Quantity.Value == 3 && e.ToItemContainerGuid == container.Guid));
    }

    [Fact]
    public async Task EventAssemble_WithTooLittleStock_ShouldThrowAndWriteNothing()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Event);
        Stock(screw, 5);

        Stock(plate, 5);

        await Assert.ThrowsAsync<FargoApplicationException>(() => EventHandler().HandleAsync(new ArticleItemEventCreateCommand(
            new ArticleItemEventCreateDto(kit.Guid, ArticleItemEventType.Assembled, 3.Amount(), ItemContainerGuid: container.Guid))));

        articleItemEventRepository.DidNotReceive().Add(Arg.Any<ArticleItemEvent>());
    }

    [Fact]
    public async Task EventAssemble_WithAFromContainer_ShouldThrow()
    {
        var (kit, _, _) = Kit(ArticleTrackingMode.Event);

        await Assert.ThrowsAsync<FargoApplicationException>(() => EventHandler().HandleAsync(new ArticleItemEventCreateCommand(
            new ArticleItemEventCreateDto(kit.Guid, ArticleItemEventType.Assembled, 1.Amount(),
                FromItemContainerGuid: container.Guid, ItemContainerGuid: container.Guid))));
    }

    [Fact]
    public async Task EventDisassemble_ShouldConsumeTheKitAndProduceTheComponents()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Event);
        Stock(kit, 4);

        await EventHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(
            kit.Guid, ArticleItemEventType.Disassembled, 2.Amount(), ItemContainerGuid: container.Guid)));

        articleItemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleGuid == kit.Guid && e.ArticleItemEventType == ArticleItemEventType.Consumed && e.Quantity.Value == 2));
        articleItemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleGuid == screw.Guid && e.ArticleItemEventType == ArticleItemEventType.Produced && e.Quantity.Value == 4));
        articleItemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleGuid == plate.Guid && e.ArticleItemEventType == ArticleItemEventType.Produced && e.Quantity.Value == 2));
    }

    [Fact]
    public async Task EventDisassemble_WithTooFewKits_ShouldThrow()
    {
        var (kit, _, _) = Kit(ArticleTrackingMode.Event);
        Stock(kit, 1);

        await Assert.ThrowsAsync<FargoApplicationException>(() => EventHandler().HandleAsync(new ArticleItemEventCreateCommand(
            new ArticleItemEventCreateDto(kit.Guid, ArticleItemEventType.Disassembled, 2.Amount(), ItemContainerGuid: container.Guid))));

        articleItemEventRepository.DidNotReceive().Add(Arg.Any<ArticleItemEvent>());
    }

    [Fact]
    public async Task EventDisassemble_WhenAComponentArticleIsInactive_ShouldThrow()
    {
        var (kit, screw, _) = Kit(ArticleTrackingMode.Event);
        Stock(kit, 4);

        screw.Deactivate();

        await Assert.ThrowsAsync<FargoApplicationException>(() => EventHandler().HandleAsync(new ArticleItemEventCreateCommand(
            new ArticleItemEventCreateDto(kit.Guid, ArticleItemEventType.Disassembled, 1.Amount(), ItemContainerGuid: container.Guid))));
    }

    [Fact]
    public async Task EventAssemble_OfAnEntityTrackedKit_ShouldThrow()
    {
        var (kit, _, _) = Kit(ArticleTrackingMode.Entity);

        await Assert.ThrowsAsync<FargoApplicationException>(() => EventHandler().HandleAsync(new ArticleItemEventCreateCommand(
            new ArticleItemEventCreateDto(kit.Guid, ArticleItemEventType.Assembled, 1.Amount(), ItemContainerGuid: container.Guid))));
    }
}

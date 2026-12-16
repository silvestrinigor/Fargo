using Fargo.Application.Commands.Items;
using Fargo.Application.Commands.Stock;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Dtos.Stock;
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
    private readonly IItemEventRepository itemEventRepository = Substitute.For<IItemEventRepository>();
    private readonly IStockEventRepository stockEventRepository = Substitute.For<IStockEventRepository>();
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
            itemEventRepository,
            stockEventRepository,
            partitionRepository,
            currentActor,
            TimeProvider.System);

    private ItemDisassembleCommandHandler DisassembleHandler()
        => new(
            new ItemService(itemRepository),
            ActorTestFactory.Resolver(userRepository),
            articleRepository,
            itemRepository,
            itemEventRepository,
            stockEventRepository,
            currentActor,
            TimeProvider.System);

    private StockAssembleCommandHandler AssembleStockHandler()
        => new(
            new ItemService(itemRepository),
            ActorTestFactory.Resolver(userRepository),
            articleRepository,
            itemRepository,
            stockEventRepository,
            stockHistoryRepository,
            currentActor,
            TimeProvider.System);

    private StockDisassembleCommandHandler DisassembleStockHandler()
        => new(
            new ItemService(itemRepository),
            ActorTestFactory.Resolver(userRepository),
            articleRepository,
            itemRepository,
            stockEventRepository,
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

        var events = itemEventRepository.AddedEvents();

        var created = Assert.Single(events, e => e.ItemEventType == ItemEventType.Created);
        Assert.Equal(kitItem.Guid, created.ItemGuid);

        Assert.Equal(3, events.Count(e => e.ItemEventType == ItemEventType.Consumed));
        Assert.All(components, c => Assert.Contains(events, e => e.ItemEventType == ItemEventType.Consumed && e.ItemGuid == c.Guid));

        Assert.Equal(4, events.Count);

        var stockEvents = stockEventRepository.AddedEvents();

        var produced = Assert.Single(stockEvents, e => e.StockEventType == StockEventType.StockProduced);
        Assert.Equal(container.Guid, produced.ContainerGuid);
        Assert.Equal(kit.Guid, produced.ArticleGuid);

        var stockConsumed = stockEvents.Where(e => e.StockEventType == StockEventType.StockConsumed).ToList();
        Assert.Equal(3, stockConsumed.Count);
        Assert.All(stockConsumed, e => Assert.Equal(container.Guid, e.ContainerGuid));

        Assert.Equal(4, stockEvents.Count);
        Assert.NotNull(created.CorrelationGuid);
        Assert.All(events, e => Assert.Equal(created.CorrelationGuid, e.CorrelationGuid));
        Assert.All(stockEvents, e => Assert.Equal(created.CorrelationGuid, e.CorrelationGuid));
    }

    [Fact]
    public async Task Assemble_WithComponentsInDifferentContainers_ShouldThrow()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        var other = Item.CreateItem(Article.NewArticleContainer(new Name("Dock")));
        var components = new[] { ComponentIn(screw, container), ComponentIn(screw, other), ComponentIn(plate, container) };

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => AssembleHandler().HandleAsync(new ItemAssembleCommand(
            new ItemAssembleDto(kit.Guid, [.. components.Select(c => c.Guid)]))));

        itemRepository.DidNotReceive().Add(Arg.Any<Item>());
    }

    [Fact]
    public async Task Assemble_WithTheWrongComponentCount_ShouldThrow()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        var components = new[] { ComponentIn(screw, container), ComponentIn(plate, container) };

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => AssembleHandler().HandleAsync(new ItemAssembleCommand(
            new ItemAssembleDto(kit.Guid, [.. components.Select(c => c.Guid)]))));
    }

    [Fact]
    public async Task Assemble_WithADuplicateComponentItem_ShouldThrow()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        var oneScrew = ComponentIn(screw, container);
        var onePlate = ComponentIn(plate, container);

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => AssembleHandler().HandleAsync(new ItemAssembleCommand(
            new ItemAssembleDto(kit.Guid, [oneScrew.Guid, oneScrew.Guid, onePlate.Guid]))));
    }

    [Fact]
    public async Task Assemble_WithAnItemThatIsNotAComponent_ShouldThrow()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        var stranger = Article.NewArticle(new Name("Washer"), ArticleTrackingMode.Entity);
        var components = new[] { ComponentIn(screw, container), ComponentIn(stranger, container), ComponentIn(plate, container) };

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => AssembleHandler().HandleAsync(new ItemAssembleCommand(
            new ItemAssembleDto(kit.Guid, [.. components.Select(c => c.Guid)]))));
    }

    [Fact]
    public async Task Assemble_OfAnEventTrackedKit_ShouldThrow()
    {
        var (kit, _, _) = Kit(ArticleTrackingMode.Event);

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => AssembleHandler().HandleAsync(new ItemAssembleCommand(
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

        var events = itemEventRepository.AddedEvents();

        Assert.Equal(3, events.Count(e => e.ItemEventType == ItemEventType.Restored));
        Assert.Equal(3, events.Count);

        var stockEvents = stockEventRepository.AddedEvents();

        var kitConsumed = Assert.Single(stockEvents, e => e.StockEventType == StockEventType.StockConsumed);
        Assert.Equal(container.Guid, kitConsumed.ContainerGuid);
        Assert.Equal(kit.Guid, kitConsumed.ArticleGuid);
        Assert.Equal(3, stockEvents.Count(e => e.StockEventType == StockEventType.StockProduced && e.ContainerGuid == container.Guid));
        Assert.Equal(4, stockEvents.Count);
        Assert.NotNull(kitConsumed.CorrelationGuid);
        Assert.All(events, e => Assert.Equal(kitConsumed.CorrelationGuid, e.CorrelationGuid));
        Assert.All(stockEvents, e => Assert.Equal(kitConsumed.CorrelationGuid, e.CorrelationGuid));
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

        itemRepository.Received(2).Add(Arg.Is<Item>(i => i != null && i.ArticleGuid == screw.Guid && i.ParentItemContainerGuid == container.Guid));

        itemRepository.Received(1).Add(Arg.Is<Item>(i => i != null && i.ArticleGuid == plate.Guid && i.ParentItemContainerGuid == container.Guid));

        itemRepository.Received(1).Remove(kitItem);

        var events = itemEventRepository.AddedEvents();

        Assert.Equal(3, events.Count(e => e.ItemEventType == ItemEventType.Created));

        var stockEvents = stockEventRepository.AddedEvents();

        Assert.Single(stockEvents, e => e.StockEventType == StockEventType.StockConsumed && e.ContainerGuid == container.Guid);
        Assert.Equal(3, stockEvents.Count(e => e.StockEventType == StockEventType.StockProduced && e.ContainerGuid == container.Guid));

        var correlation = stockEvents[0].CorrelationGuid;
        Assert.NotNull(correlation);
        Assert.All(events, e => Assert.Equal(correlation, e.CorrelationGuid));
        Assert.All(stockEvents, e => Assert.Equal(correlation, e.CorrelationGuid));
    }

    [Fact]
    public async Task Disassemble_OfALostKitItem_ShouldThrow()
    {
        var (kit, _, _) = Kit(ArticleTrackingMode.Entity);
        var kitItem = Item.CreateItem(kit);
        kitItem.PlaceInsideContainer(container);

        kitItem.MarkLost();

        itemRepository.GetByGuidAsync(kitItem.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(kitItem));

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => DisassembleHandler().HandleAsync(
            new ItemDisassembleCommand(new ItemDisassembleDto(kitItem.Guid))));
    }

    // Event-tracked, through the stock endpoints

    [Fact]
    public async Task StockAssemble_ShouldConsumeEachComponentAndProduceTheKit_WithOneCorrelation()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Event);
        Stock(screw, 10);

        Stock(plate, 5);

        var correlation = await AssembleStockHandler().HandleAsync(new StockAssembleCommand(new StockAssemblyDto(
            kit.Guid, container.Guid, 3.Amount())));

        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.ArticleGuid == screw.Guid && e.StockEventType == StockEventType.StockConsumed && e.Quantity.Amount == 6
            && e.ContainerGuid == container.Guid && e.CorrelationGuid == correlation));
        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.ArticleGuid == plate.Guid && e.StockEventType == StockEventType.StockConsumed && e.Quantity.Amount == 3
            && e.CorrelationGuid == correlation));
        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.ArticleGuid == kit.Guid && e.StockEventType == StockEventType.StockProduced
            && e.Quantity.Amount == 3 && e.ContainerGuid == container.Guid && e.CorrelationGuid == correlation));
    }

    [Fact]
    public async Task StockAssemble_WithTooLittleStock_ShouldThrowAndWriteNothing()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Event);
        Stock(screw, 5);

        Stock(plate, 5);

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => AssembleStockHandler().HandleAsync(new StockAssembleCommand(
            new StockAssemblyDto(kit.Guid, container.Guid, 3.Amount()))));

        stockEventRepository.DidNotReceive().Add(Arg.Any<StockEvent>());
    }

    [Fact]
    public async Task StockDisassemble_ShouldConsumeTheKitAndProduceTheComponents()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Event);
        Stock(kit, 4);

        var correlation = await DisassembleStockHandler().HandleAsync(new StockDisassembleCommand(new StockAssemblyDto(
            kit.Guid, container.Guid, 2.Amount())));

        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.ArticleGuid == kit.Guid && e.StockEventType == StockEventType.StockConsumed && e.Quantity.Amount == 2
            && e.CorrelationGuid == correlation));
        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.ArticleGuid == screw.Guid && e.StockEventType == StockEventType.StockProduced && e.Quantity.Amount == 4
            && e.CorrelationGuid == correlation));
        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.ArticleGuid == plate.Guid && e.StockEventType == StockEventType.StockProduced && e.Quantity.Amount == 2
            && e.CorrelationGuid == correlation));
    }

    [Fact]
    public async Task StockDisassemble_WithTooFewKits_ShouldThrow()
    {
        var (kit, _, _) = Kit(ArticleTrackingMode.Event);
        Stock(kit, 1);

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => DisassembleStockHandler().HandleAsync(new StockDisassembleCommand(
            new StockAssemblyDto(kit.Guid, container.Guid, 2.Amount()))));

        stockEventRepository.DidNotReceive().Add(Arg.Any<StockEvent>());
    }

    [Fact]
    public async Task StockDisassemble_WhenAComponentArticleIsInactive_ShouldThrow()
    {
        var (kit, screw, _) = Kit(ArticleTrackingMode.Event);
        Stock(kit, 4);

        screw.Deactivate();

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => DisassembleStockHandler().HandleAsync(new StockDisassembleCommand(
            new StockAssemblyDto(kit.Guid, container.Guid, 1.Amount()))));
    }

    [Fact]
    public async Task StockAssemble_OfAnEntityTrackedKit_ShouldThrow()
    {
        var (kit, _, _) = Kit(ArticleTrackingMode.Entity);

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => AssembleStockHandler().HandleAsync(new StockAssembleCommand(
            new StockAssemblyDto(kit.Guid, container.Guid, 1.Amount()))));
    }
}
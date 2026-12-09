using Fargo.Application.Commands.Articles;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Assemblies;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Tests.Common;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Assemblies;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using NSubstitute;
using UnitsNet;
using UnitsNet.NumberExtensions.NumberToScalar;

namespace Fargo.Application.Tests.Assemblies;

public class ArticleAssemblyCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IArticleRepository articleRepository = Substitute.For<IArticleRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IAssemblyRepository assemblyRepository = Substitute.For<IAssemblyRepository>();
    private readonly IArticleItemEventRepository articleItemEventRepository = Substitute.For<IArticleItemEventRepository>();
    private readonly IItemEventRepository itemEventRepository = Substitute.For<IItemEventRepository>();
    private readonly IItemStockHistoryRepository stockHistoryRepository = Substitute.For<IItemStockHistoryRepository>();
    private readonly IPartitionRepository partitionRepository = Substitute.For<IPartitionRepository>();
    private readonly TestCurrentActor currentActor = new();

    private readonly Item source = Item.CreateItem(Article.NewArticleContainer(new Name("Shelf")));
    private readonly Item destination = Item.CreateItem(Article.NewArticleContainer(new Name("Dock")));

    public ArticleAssemblyCommandHandlerTests()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.AssembleArticle]);

        itemRepository.GetByGuidAsync(source.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(source));
        itemRepository.GetByGuidAsync(destination.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(destination));
    }

    private ArticleAssembleCommandHandler AssembleHandler()
        => new(
            new ItemService(itemRepository),
            ActorTestFactory.Resolver(userRepository),
            articleRepository,
            itemRepository,
            assemblyRepository,
            articleItemEventRepository,
            itemEventRepository,
            stockHistoryRepository,
            partitionRepository,
            currentActor,
            TimeProvider.System);

    private ArticleDisassembleCommandHandler DisassembleHandler()
        => new(
            new ItemService(itemRepository),
            ActorTestFactory.Resolver(userRepository),
            articleRepository,
            itemRepository,
            assemblyRepository,
            articleItemEventRepository,
            itemEventRepository,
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

    private void Stock(Article article, double net)
        => itemRepository.GetEventNetQuantityAsync(article.Guid, source.Guid, Arg.Any<CancellationToken>()).Returns(net);

    [Fact]
    public async Task Assemble_EventTracked_ShouldConsumeEachComponentAndProduceTheKit()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Event);
        Stock(screw, 10);
        Stock(plate, 5);

        var guid = await AssembleHandler().HandleAsync(new ArticleAssembleCommand(
            kit.Guid, new ArticleAssembleDto(3.Amount(), source.Guid, destination.Guid)));

        articleItemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleGuid == screw.Guid && e.ArticleItemEventType == ArticleItemEventType.Consumed
            && e.Quantity.Value == 6 && e.OperationGuid == guid));
        articleItemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleGuid == plate.Guid && e.ArticleItemEventType == ArticleItemEventType.Consumed && e.Quantity.Value == 3));
        articleItemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleGuid == kit.Guid && e.ArticleItemEventType == ArticleItemEventType.Produced
            && e.Quantity.Value == 3 && e.ToItemContainerGuid == destination.Guid));
        assemblyRepository.Received(1).Add(Arg.Is<Assembly>(a => a.Guid == guid && a.Direction == AssemblyDirection.Assemble));
    }

    [Fact]
    public async Task Assemble_EventTracked_WithTooLittleStock_ShouldThrowAndWriteNothing()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Event);
        Stock(screw, 5);
        Stock(plate, 5);

        await Assert.ThrowsAsync<FargoApplicationException>(() => AssembleHandler().HandleAsync(new ArticleAssembleCommand(
            kit.Guid, new ArticleAssembleDto(3.Amount(), source.Guid, destination.Guid))));

        articleItemEventRepository.DidNotReceive().Add(Arg.Any<ArticleItemEvent>());
        assemblyRepository.DidNotReceive().Add(Arg.Any<Assembly>());
    }

    [Fact]
    public async Task Assemble_WhenPermissionDenied_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(() => AssembleHandler().HandleAsync(
            new ArticleAssembleCommand(Guid.NewGuid(), new ArticleAssembleDto(1.Amount(), source.Guid, destination.Guid))));
    }

    [Fact]
    public async Task Assemble_EntityTracked_ShouldConsumeTheSoonestExpiringItemsIntoANewKitItem()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        var screws = new[] { Item.CreateItem(screw), Item.CreateItem(screw) };
        var plates = new[] { Item.CreateItem(plate) };
        itemRepository.GetAssemblableItemsAsync(screw.Guid, source.Guid, 2, Arg.Any<CancellationToken>()).Returns(screws);
        itemRepository.GetAssemblableItemsAsync(plate.Guid, source.Guid, 1, Arg.Any<CancellationToken>()).Returns(plates);

        Item? kitItem = null;
        itemRepository.When(r => r.Add(Arg.Any<Item>())).Do(call => kitItem = call.Arg<Item>());

        await AssembleHandler().HandleAsync(new ArticleAssembleCommand(
            kit.Guid, new ArticleAssembleDto(1.Amount(), source.Guid, destination.Guid)));

        Assert.NotNull(kitItem);
        Assert.Equal(kit.Guid, kitItem.ArticleGuid);
        Assert.Equal(destination.Guid, kitItem.ParentItemContainerGuid);
        Assert.All(screws.Concat(plates), item =>
        {
            Assert.Equal(ItemStatus.Consumed, item.Status);
            Assert.Equal(kitItem.Guid, item.ParentItemContainerGuid);
        });
        articleItemEventRepository.Received(3).Add(Arg.Is<ArticleItemEvent>(e => e.ArticleItemEventType == ArticleItemEventType.Consumed));
        articleItemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e => e.ArticleItemEventType == ArticleItemEventType.Produced));
    }

    [Fact]
    public async Task Assemble_EntityTracked_WithTooFewItems_ShouldThrow()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        itemRepository.GetAssemblableItemsAsync(screw.Guid, source.Guid, 2, Arg.Any<CancellationToken>())
            .Returns(new[] { Item.CreateItem(screw) });
        itemRepository.GetAssemblableItemsAsync(plate.Guid, source.Guid, 1, Arg.Any<CancellationToken>())
            .Returns(new[] { Item.CreateItem(plate) });

        await Assert.ThrowsAsync<FargoApplicationException>(() => AssembleHandler().HandleAsync(new ArticleAssembleCommand(
            kit.Guid, new ArticleAssembleDto(1.Amount(), source.Guid, destination.Guid))));

        itemRepository.DidNotReceive().Add(Arg.Any<Item>());
    }

    [Fact]
    public async Task Assemble_EntityTracked_WithExplicitItemsOfTheWrongCount_ShouldThrow()
    {
        var (kit, screw, _) = Kit(ArticleTrackingMode.Entity);
        var oneScrew = Item.CreateItem(screw);
        oneScrew.PlaceInsideContainer(source);
        itemRepository.GetByGuidAsync(oneScrew.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(oneScrew));

        await Assert.ThrowsAsync<FargoApplicationException>(() => AssembleHandler().HandleAsync(new ArticleAssembleCommand(
            kit.Guid, new ArticleAssembleDto(1.Amount(), source.Guid, destination.Guid, ComponentItemGuids: [oneScrew.Guid]))));
    }

    [Fact]
    public async Task Assemble_EntityTracked_WithAFractionalQuantity_ShouldThrow()
    {
        var (kit, _, _) = Kit(ArticleTrackingMode.Entity);

        await Assert.ThrowsAsync<FargoApplicationException>(() => AssembleHandler().HandleAsync(new ArticleAssembleCommand(
            kit.Guid, new ArticleAssembleDto(1.5.Amount(), source.Guid, destination.Guid))));
    }

    [Fact]
    public async Task Disassemble_EventTracked_ShouldConsumeTheKitAndProduceTheComponents()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Event);
        Stock(kit, 4);

        await DisassembleHandler().HandleAsync(new ArticleDisassembleCommand(
            kit.Guid, new ArticleDisassembleDto(2.Amount(), source.Guid, destination.Guid)));

        articleItemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleGuid == kit.Guid && e.ArticleItemEventType == ArticleItemEventType.Consumed && e.Quantity.Value == 2));
        articleItemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleGuid == screw.Guid && e.ArticleItemEventType == ArticleItemEventType.Produced && e.Quantity.Value == 4));
        articleItemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleGuid == plate.Guid && e.ArticleItemEventType == ArticleItemEventType.Produced && e.Quantity.Value == 2));
    }

    [Fact]
    public async Task Disassemble_EventTracked_WithTooFewKits_ShouldThrow()
    {
        var (kit, _, _) = Kit(ArticleTrackingMode.Event);
        Stock(kit, 1);

        await Assert.ThrowsAsync<FargoApplicationException>(() => DisassembleHandler().HandleAsync(new ArticleDisassembleCommand(
            kit.Guid, new ArticleDisassembleDto(2.Amount(), source.Guid, destination.Guid))));

        articleItemEventRepository.DidNotReceive().Add(Arg.Any<ArticleItemEvent>());
    }

    [Fact]
    public async Task Disassemble_WhenAComponentArticleIsInactive_ShouldThrow()
    {
        var (kit, screw, _) = Kit(ArticleTrackingMode.Event);
        Stock(kit, 4);
        screw.Deactivate();

        await Assert.ThrowsAsync<FargoApplicationException>(() => DisassembleHandler().HandleAsync(new ArticleDisassembleCommand(
            kit.Guid, new ArticleDisassembleDto(1.Amount(), source.Guid, destination.Guid))));
    }

    [Fact]
    public async Task Disassemble_EntityTracked_ShouldRestoreTheConsumedComponentsAndDeleteTheKitItem()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        var kitItem = Item.CreateItem(kit);
        kitItem.PlaceInsideContainer(source);
        var components = new[] { Item.CreateItem(screw), Item.CreateItem(screw), Item.CreateItem(plate) };

        foreach (var component in components)
        {
            component.Consume(kitItem);
        }

        itemRepository.GetByGuidAsync(kitItem.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(kitItem));
        itemRepository.GetConsumedComponentsAsync(kitItem.Guid, Arg.Any<CancellationToken>()).Returns(components);

        await DisassembleHandler().HandleAsync(new ArticleDisassembleCommand(
            kit.Guid, new ArticleDisassembleDto(1.Amount(), source.Guid, destination.Guid, KitItemGuids: [kitItem.Guid])));

        Assert.All(components, item =>
        {
            Assert.Equal(ItemStatus.Active, item.Status);
            Assert.Equal(destination.Guid, item.ParentItemContainerGuid);
        });
        itemRepository.Received(1).Remove(kitItem);
        itemRepository.DidNotReceive().Add(Arg.Any<Item>());
    }

    [Fact]
    public async Task Disassemble_EntityTracked_OfAKitNotAssembledByFargo_ShouldCreateNewComponents()
    {
        var (kit, screw, plate) = Kit(ArticleTrackingMode.Entity);
        var kitItem = Item.CreateItem(kit);
        kitItem.PlaceInsideContainer(source);
        itemRepository.GetByGuidAsync(kitItem.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(kitItem));
        itemRepository.GetConsumedComponentsAsync(kitItem.Guid, Arg.Any<CancellationToken>()).Returns(Array.Empty<Item>());

        await DisassembleHandler().HandleAsync(new ArticleDisassembleCommand(
            kit.Guid, new ArticleDisassembleDto(1.Amount(), source.Guid, destination.Guid, KitItemGuids: [kitItem.Guid])));

        itemRepository.Received(2).Add(Arg.Is<Item>(i => i.ArticleGuid == screw.Guid && i.ParentItemContainerGuid == destination.Guid));
        itemRepository.Received(1).Add(Arg.Is<Item>(i => i.ArticleGuid == plate.Guid && i.ParentItemContainerGuid == destination.Guid));
        itemRepository.Received(1).Remove(kitItem);
    }

    [Fact]
    public async Task Disassemble_EntityTracked_WithALostKitItem_ShouldThrow()
    {
        var (kit, _, _) = Kit(ArticleTrackingMode.Entity);
        var kitItem = Item.CreateItem(kit);
        kitItem.PlaceInsideContainer(source);
        kitItem.MarkLost();
        itemRepository.GetByGuidAsync(kitItem.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(kitItem));

        await Assert.ThrowsAsync<FargoApplicationException>(() => DisassembleHandler().HandleAsync(new ArticleDisassembleCommand(
            kit.Guid, new ArticleDisassembleDto(1.Amount(), source.Guid, destination.Guid, KitItemGuids: [kitItem.Guid]))));
    }
}

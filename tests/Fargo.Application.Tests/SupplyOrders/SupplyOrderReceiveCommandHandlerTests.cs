using Fargo.Application.Commands.SupplyOrders;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.SupplyOrders;
using Fargo.Application.Tests.Common;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.SupplyOrders;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using NSubstitute;
using UnitsNet;
using UnitsNet.NumberExtensions.NumberToScalar;

namespace Fargo.Application.Tests.SupplyOrders;

public class SupplyOrderReceiveCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly ISupplyOrderRepository supplyOrderRepository = Substitute.For<ISupplyOrderRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IItemEventRepository itemEventRepository = Substitute.For<IItemEventRepository>();
    private readonly IStockEventRepository stockEventRepository = Substitute.For<IStockEventRepository>();
    private readonly TestCurrentActor currentActor = new();

    private SupplyOrderReceiveCommandHandler CreateHandler()
        => new(
            new ItemService(itemRepository),
            ActorTestFactory.Resolver(userRepository),
            supplyOrderRepository,
            itemRepository,
            itemEventRepository,
            stockEventRepository,
            currentActor,
            TimeProvider.System);

    private static Scalar Qty(double value) => value.Amount();

    private SupplyOrder PlacedOrder(Article article, Scalar ordered, Item? container = null)
    {
        var order = SupplyOrder.NewSupplyOrder(new Name("PO-1"), TimeProvider.System.GetUtcNow());
        order.AddLine(article, ordered);

        order.SetReceivingContainer(container ?? Item.CreateItem(Article.NewArticleContainer(new Name("Dock"))));

        order.Place(TimeProvider.System.GetUtcNow());
        supplyOrderRepository.GetByGuidAsync(order.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<SupplyOrder?>(order));
        return order;
    }

    [Fact]
    public async Task HandleAsync_EventTracked_ShouldAppendCreationEvent()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReceiveSupplyOrder]);
        var article = Article.NewArticle(new Name("Bulk sand"), ArticleTrackingMode.Event);
        var order = PlacedOrder(article, Qty(100));

        var command = new SupplyOrderReceiveCommand(order.Guid, new SupplyOrderReceiveDto(
            [new SupplyOrderReceiveLineDto(article.Guid, Qty(40.5))]));

        await CreateHandler().HandleAsync(command);

        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.ArticleGuid == article.Guid && e.StockEventType == StockEventType.StockAdded));
        itemRepository.DidNotReceive().Add(Arg.Any<Item>());
    }

    [Fact]
    public async Task HandleAsync_EventTracked_ShouldRecordReceiptWithoutItemGuids()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReceiveSupplyOrder]);
        var article = Article.NewArticle(new Name("Bulk sand"), ArticleTrackingMode.Event);
        var order = PlacedOrder(article, Qty(100));

        await CreateHandler().HandleAsync(new SupplyOrderReceiveCommand(order.Guid, new SupplyOrderReceiveDto(
            [new SupplyOrderReceiveLineDto(article.Guid, Qty(40.5))])));

        var receipt = Assert.Single(order.Receipts);
        Assert.Equal(order.ReceivingContainerGuid, receipt.ReceivingContainerGuid);
        var line = Assert.Single(receipt.Lines);
        Assert.Equal(article.Guid, line.ArticleGuid);
        Assert.Equal(40.5d, line.Quantity.Value);
        Assert.Empty(line.CreatedItemGuids);
    }

    [Fact]
    public async Task HandleAsync_EntityTracked_ShouldCreateItemsAndRecordReceiptWithTheirGuids()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReceiveSupplyOrder]);
        var article = Article.NewArticle(new Name("Serial widget"), ArticleTrackingMode.Entity);
        var order = PlacedOrder(article, Qty(3));

        var created = new List<Item>();
        itemRepository.When(r => r.Add(Arg.Any<Item>())).Do(call => created.Add(call.Arg<Item>()));

        await CreateHandler().HandleAsync(new SupplyOrderReceiveCommand(order.Guid, new SupplyOrderReceiveDto(
            [new SupplyOrderReceiveLineDto(article.Guid, Qty(3))])));

        itemRepository.Received(3).Add(Arg.Any<Item>());

        var receipt = Assert.Single(order.Receipts);
        var line = Assert.Single(receipt.Lines);
        Assert.Equal(3, line.CreatedItemGuids.Length);
        Assert.Equal(created.Select(i => i.Guid).OrderBy(g => g), line.CreatedItemGuids.OrderBy(g => g));
        Assert.Equal(SupplyOrderStatus.Received, order.Status);
    }

    [Fact]
    public async Task HandleAsync_EntityTrackedWithFractionalQuantity_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReceiveSupplyOrder]);
        var article = Article.NewArticle(new Name("Serial widget"), ArticleTrackingMode.Entity);
        var order = PlacedOrder(article, Qty(3));

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => CreateHandler().HandleAsync(
            new SupplyOrderReceiveCommand(order.Guid, new SupplyOrderReceiveDto(
                [new SupplyOrderReceiveLineDto(article.Guid, Qty(1.5))]))));

        Assert.Empty(order.Receipts);
    }

    [Fact]
    public async Task HandleAsync_WhenFullyReceived_ShouldSetStatusReceived()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReceiveSupplyOrder]);
        var article = Article.NewArticle(new Name("Widget"), ArticleTrackingMode.Event);
        var order = PlacedOrder(article, Qty(5));

        await CreateHandler().HandleAsync(new SupplyOrderReceiveCommand(order.Guid, new SupplyOrderReceiveDto(
            [new SupplyOrderReceiveLineDto(article.Guid, Qty(5))])));

        Assert.Equal(SupplyOrderStatus.Received, order.Status);
        Assert.True(order.Lines.Single().IsFullyReceived);
        Assert.False(order.Lines.Single().IsOverReceived);
    }

    [Fact]
    public async Task HandleAsync_WhenOverReceived_ShouldFlagOverReceiptAndStayReceived()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReceiveSupplyOrder]);
        var article = Article.NewArticle(new Name("Widget"), ArticleTrackingMode.Event);
        var order = PlacedOrder(article, Qty(5));

        // Receive 5 (fully received), then 2 more (over-receipt) while already Received.
        await CreateHandler().HandleAsync(new SupplyOrderReceiveCommand(order.Guid, new SupplyOrderReceiveDto(
            [new SupplyOrderReceiveLineDto(article.Guid, Qty(5))])));
        await CreateHandler().HandleAsync(new SupplyOrderReceiveCommand(order.Guid, new SupplyOrderReceiveDto(
            [new SupplyOrderReceiveLineDto(article.Guid, Qty(2))])));

        Assert.Equal(SupplyOrderStatus.Received, order.Status);
        Assert.True(order.Lines.Single().IsOverReceived);
        Assert.Equal(7d, order.Lines.Single().ReceivedQuantity.Value);
    }

    [Fact]
    public async Task HandleAsync_WhenArticleNotOnOrder_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReceiveSupplyOrder]);
        var article = Article.NewArticle(new Name("Widget"), ArticleTrackingMode.Event);
        var order = PlacedOrder(article, Qty(5));

        var command = new SupplyOrderReceiveCommand(order.Guid, new SupplyOrderReceiveDto(
            [new SupplyOrderReceiveLineDto(Guid.NewGuid(), Qty(1))]));

        await Assert.ThrowsAnyAsync<FargoApplicationException>(
            () => CreateHandler().HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_WhenPermissionDenied_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new SupplyOrderReceiveCommand(
                Guid.NewGuid(),
                new SupplyOrderReceiveDto([new SupplyOrderReceiveLineDto(Guid.NewGuid(), Qty(1))]))));
    }

    [Fact]
    public async Task HandleAsync_WithEnforceMaxMass_ShouldCheckTheSumOfEveryLineOnce()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReceiveSupplyOrder]);
        var sand = Article.NewArticle(new Name("Bulk sand"), ArticleTrackingMode.Event);
        sand.SetMetrics(Mass.FromKilograms(1), null, null, null);
        var dock = Item.CreateItem(Article.NewArticleContainer(new Name("Dock"), Mass.FromKilograms(100)));
        var order = PlacedOrder(sand, Qty(500), dock);
        itemRepository.GetContentsMassAsync(dock.Guid, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsMass(Mass.FromKilograms(30), 0)));

        await Assert.ThrowsAnyAsync<FargoCoreException>(() => CreateHandler().HandleAsync(new SupplyOrderReceiveCommand(
            order.Guid,
            new SupplyOrderReceiveDto([new SupplyOrderReceiveLineDto(sand.Guid, Qty(71))], EnforceMaxMass: true))));

        stockEventRepository.DidNotReceive().Add(Arg.Any<StockEvent>());

        await CreateHandler().HandleAsync(new SupplyOrderReceiveCommand(
            order.Guid,
            new SupplyOrderReceiveDto([new SupplyOrderReceiveLineDto(sand.Guid, Qty(70))], EnforceMaxMass: true)));

        stockEventRepository.Received(1).Add(Arg.Any<StockEvent>());

        await itemRepository.Received(2).AcquireContainerCapacityLockAsync(dock.Guid, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WithEnforceMaxVolume_ShouldCheckTheSumOfEveryLineOnce()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReceiveSupplyOrder]);
        var tiles = Article.NewArticle(new Name("Tiles"), ArticleTrackingMode.Event);
        tiles.SetMetrics(null, Length.FromMeters(1), Length.FromMeters(1), Length.FromMeters(1));
        var dock = Item.CreateItem(Article.NewArticleContainer(new Name("Dock"), maxVolume: Volume.FromCubicMeters(100)));
        var order = PlacedOrder(tiles, Qty(500), dock);
        itemRepository.GetDirectContentsVolumeAsync(dock.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsVolume(Volume.FromCubicMeters(30), 0)));

        await Assert.ThrowsAnyAsync<FargoCoreException>(() => CreateHandler().HandleAsync(new SupplyOrderReceiveCommand(
            order.Guid,
            new SupplyOrderReceiveDto([new SupplyOrderReceiveLineDto(tiles.Guid, Qty(71))], EnforceMaxVolume: true))));

        stockEventRepository.DidNotReceive().Add(Arg.Any<StockEvent>());

        await CreateHandler().HandleAsync(new SupplyOrderReceiveCommand(
            order.Guid,
            new SupplyOrderReceiveDto([new SupplyOrderReceiveLineDto(tiles.Guid, Qty(70))], EnforceMaxVolume: true)));

        stockEventRepository.Received(1).Add(Arg.Any<StockEvent>());

        await itemRepository.Received(2).AcquireContainerCapacityLockAsync(dock.Guid, Arg.Any<CancellationToken>());

        await itemRepository.DidNotReceiveWithAnyArgs().GetContentsMassAsync(default, default);
    }
}

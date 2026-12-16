using Fargo.Application.Commands.Stock;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Stock;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Tests.Common;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using UnitsNet;

namespace Fargo.Application.Tests.Stock;

public class StockCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IArticleRepository articleRepository = Substitute.For<IArticleRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IStockEventRepository stockEventRepository = Substitute.For<IStockEventRepository>();
    private readonly IItemStockHistoryRepository stockHistory = Substitute.For<IItemStockHistoryRepository>();
    private readonly TestCurrentActor currentActor = new();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 6, 7, 8, 9, TimeSpan.Zero));

    private StockAddCommandHandler AddHandler()
        => new(new ItemService(itemRepository), ActorTestFactory.Resolver(userRepository), articleRepository, itemRepository,
            stockEventRepository, stockHistory, currentActor, clock);

    private StockRemoveCommandHandler RemoveHandler()
        => new(ActorTestFactory.Resolver(userRepository), articleRepository, itemRepository, stockEventRepository,
            stockHistory, currentActor, clock);

    private StockMoveCommandHandler MoveHandler()
        => new(new ItemService(itemRepository), ActorTestFactory.Resolver(userRepository), articleRepository, itemRepository,
            stockEventRepository, stockHistory, currentActor, clock);

    private StockMarkLostCommandHandler LostHandler()
        => new(ActorTestFactory.Resolver(userRepository), articleRepository, itemRepository, stockEventRepository,
            stockHistory, currentActor, clock);

    private StockMarkFoundCommandHandler FoundHandler()
        => new(new ItemService(itemRepository), ActorTestFactory.Resolver(userRepository), articleRepository, itemRepository,
            stockEventRepository, stockHistory, currentActor, clock);

    private static Scalar Qty(double amount) => Scalar.FromAmount(amount);

    private Article ConfigureEventArticle(params ActionType[] permissions)
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions.Length == 0 ? [ActionType.CreateItem] : permissions);
        var article = Article.NewArticle(new Name("Bulk sand"), ArticleTrackingMode.Event);
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));
        return article;
    }

    private Item ConfigureContainer(Article? containerArticle = null)
    {
        var container = Item.CreateItem(containerArticle ?? Article.NewArticleContainer(new Name("Silo")));
        itemRepository.GetByGuidAsync(container.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(container));
        return container;
    }

    private Task<Guid> Add(Article article, Item container, double quantity, DateTimeOffset? occurredAt = null, bool enforceMaxMass = false, bool enforceMaxVolume = false)
        => AddHandler().HandleAsync(new StockAddCommand(new StockIncreaseDto(article.Guid, container.Guid, Qty(quantity), occurredAt, enforceMaxMass, enforceMaxVolume)));

    [Fact]
    public async Task Add_RecordsAStockAddedEventOwnedByTheContainer_AndReturnsItsGuid()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        var result = await Add(article, container, 120);

        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.Guid == result
            && e.StockEventType == StockEventType.StockAdded
            && e.ContainerGuid == container.Guid
            && e.ArticleGuid == article.Guid
            && e.Quantity.Amount == 120
            && e.StockEffect == StockEffect.Increase));
    }

    [Fact]
    public async Task Remove_RecordsAStockRemovedEventOwnedByTheContainer()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        var result = await RemoveHandler().HandleAsync(new StockRemoveCommand(new StockDecreaseDto(article.Guid, container.Guid, Qty(7))));

        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.Guid == result
            && e.StockEventType == StockEventType.StockRemoved
            && e.ContainerGuid == container.Guid
            && e.StockEffect == StockEffect.Decrease));
    }

    [Fact]
    public async Task Move_RecordsOneEventPerContainer_AndReturnsTheirCorrelation()
    {
        var article = ConfigureEventArticle();
        var from = ConfigureContainer();
        var to = ConfigureContainer();

        var result = await MoveHandler().HandleAsync(new StockMoveCommand(new StockMoveDto(article.Guid, from.Guid, to.Guid, Qty(50))));

        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.StockEventType == StockEventType.StockMovedTo && e.ContainerGuid == from.Guid && e.CorrelationGuid == result));
        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.StockEventType == StockEventType.StockMovedFrom && e.ContainerGuid == to.Guid && e.CorrelationGuid == result));
    }

    [Fact]
    public async Task Move_WhenTheCallerCannotAccessTheDestination_RecordsNothing()
    {
        var article = ConfigureEventArticle();
        var from = ConfigureContainer();
        var missing = Guid.NewGuid();
        itemRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => MoveHandler().HandleAsync(new StockMoveCommand(new StockMoveDto(article.Guid, from.Guid, missing, Qty(1)))));

        stockEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task Move_WithEnforceMaxMass_ChecksTheDestination()
    {
        var article = ConfigureEventArticle();
        article.SetMetrics(Mass.FromKilograms(2), null, null, null);
        var from = ConfigureContainer();
        var to = ConfigureContainer(Article.NewArticleContainer(new Name("Silo"), Mass.FromKilograms(100)));
        itemRepository.GetContentsMassAsync(to.Guid, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsMass(Mass.FromKilograms(60), 0)));

        await Assert.ThrowsAnyAsync<FargoCoreException>(
            () => MoveHandler().HandleAsync(new StockMoveCommand(new StockMoveDto(article.Guid, from.Guid, to.Guid, Qty(25), EnforceMaxMass: true))));

        stockEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task WhenArticleIsEntityTracked_RejectsAndRecordsNothing()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Widget"), ArticleTrackingMode.Entity);
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));
        var container = ConfigureContainer();

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => Add(article, container, 1));

        stockEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task WhenPermissionDenied_Throws()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => AddHandler().HandleAsync(new StockAddCommand(new StockIncreaseDto(Guid.NewGuid(), Guid.NewGuid(), Qty(1)))));
    }

    [Fact]
    public async Task WhenArticleNotFound_Throws()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var missing = Guid.NewGuid();
        articleRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Article?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => AddHandler().HandleAsync(new StockAddCommand(new StockIncreaseDto(missing, Guid.NewGuid(), Qty(1)))));
    }

    [Fact]
    public async Task WhenContainerNotFound_Throws()
    {
        var article = ConfigureEventArticle();
        var missing = Guid.NewGuid();
        itemRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => AddHandler().HandleAsync(new StockAddCommand(new StockIncreaseDto(article.Guid, missing, Qty(1)))));
    }

    [Fact]
    public async Task WhenOccurredAtNotProvided_UsesTheClock()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        await Add(article, container, 1);

        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null && e.OccurredAt == clock.GetUtcNow()));
    }

    [Fact]
    public async Task WhenOccurredAtProvided_KeepsTheBackdatedInstant()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();
        var backdated = clock.GetUtcNow().AddDays(-3);

        await Add(article, container, 1, backdated);

        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null && e.OccurredAt == backdated));
    }

    [Fact]
    public async Task RecordsTheCallerAsTheActorOfTheEvent()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        await Add(article, container, 1);

        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null && e.ActorGuid == currentActor.Guid));
    }

    [Fact]
    public async Task TakesTheSharedStockLockOfTheArticle()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        await Add(article, container, 1);

        await stockHistory.Received(1).AcquireArticleStockLockAsync(article.Guid, false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task WhenDatedBeforeTheStockHistoryHorizon_RejectsAndRecordsNothing()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();
        var horizon = clock.GetUtcNow().AddDays(-30);
        stockHistory.GetHorizonAsync(article.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<DateTimeOffset?>(horizon));

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => Add(article, container, 1, horizon.AddTicks(-1)));

        stockEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task WhenDatedAtTheStockHistoryHorizon_Records()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();
        var horizon = clock.GetUtcNow().AddDays(-30);
        stockHistory.GetHorizonAsync(article.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<DateTimeOffset?>(horizon));

        await Add(article, container, 1, horizon);

        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null && e.OccurredAt == horizon));
    }

    [Fact]
    public async Task Add_WithEnforceMaxMass_ChecksQuantityTimesUnitMassAgainstTheContainer()
    {
        var article = ConfigureEventArticle();
        article.SetMetrics(Mass.FromKilograms(2), null, null, null);
        var silo = ConfigureContainer(Article.NewArticleContainer(new Name("Silo"), Mass.FromKilograms(100)));
        itemRepository.GetContentsMassAsync(silo.Guid, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsMass(Mass.FromKilograms(60), 0)));

        // 25 units of 2 kg is 50 kg, on top of 60 kg, over 100 kg.
        await Assert.ThrowsAnyAsync<FargoCoreException>(() => Add(article, silo, 25, enforceMaxMass: true));

        stockEventRepository.DidNotReceiveWithAnyArgs().Add(default!);

        // 20 units is 40 kg, exactly the room left.
        await Add(article, silo, 20, enforceMaxMass: true);

        stockEventRepository.Received(1).Add(Arg.Any<StockEvent>());

        await itemRepository.Received(2).AcquireContainerCapacityLockAsync(silo.Guid, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Add_WithoutEnforceMaxMass_WeighsNothing()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        await Add(article, container, 1_000_000);

        await itemRepository.DidNotReceiveWithAnyArgs().GetContentsMassAsync(default, default);
    }

    [Fact]
    public async Task Add_WithEnforceMaxVolume_ChecksQuantityTimesVolumeAgainstTheContainer()
    {
        var article = ConfigureEventArticle();
        article.SetMetrics(null, Length.FromMeters(1), Length.FromMeters(2), Length.FromMeters(1));
        var yard = ConfigureContainer(Article.NewArticleContainer(new Name("Yard"), maxVolume: Volume.FromCubicMeters(100)));
        itemRepository.GetDirectContentsVolumeAsync(yard.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsVolume(Volume.FromCubicMeters(60), 0)));

        // 21 units of 2 m3 is 42 m3, on top of 60 m3, over 100 m3.
        await Assert.ThrowsAnyAsync<FargoCoreException>(() => Add(article, yard, 21, enforceMaxVolume: true));

        stockEventRepository.DidNotReceiveWithAnyArgs().Add(default!);

        // 20 units is 40 m3, exactly the room left.
        await Add(article, yard, 20, enforceMaxVolume: true);

        stockEventRepository.Received(1).Add(Arg.Any<StockEvent>());

        await itemRepository.DidNotReceiveWithAnyArgs().GetContentsMassAsync(default, default);
    }

    [Fact]
    public async Task LostAndFound_NeedTheMarkItemLostPermissionNotCreateItem()
    {
        var article = ConfigureEventArticle(ActionType.CreateItem);
        var container = ConfigureContainer();

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => LostHandler().HandleAsync(new StockMarkLostCommand(new StockDecreaseDto(article.Guid, container.Guid, Qty(1)))));
        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => FoundHandler().HandleAsync(new StockMarkFoundCommand(new StockIncreaseDto(article.Guid, container.Guid, Qty(1)))));

        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MarkItemLost]);

        await LostHandler().HandleAsync(new StockMarkLostCommand(new StockDecreaseDto(article.Guid, container.Guid, Qty(4))));
        await FoundHandler().HandleAsync(new StockMarkFoundCommand(new StockIncreaseDto(article.Guid, container.Guid, Qty(2))));

        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.StockEventType == StockEventType.StockLost && e.ContainerGuid == container.Guid && e.StockEffect == StockEffect.Decrease));
        stockEventRepository.Received(1).Add(Arg.Is<StockEvent>(e => e != null &&
            e.StockEventType == StockEventType.StockFound && e.ContainerGuid == container.Guid && e.StockEffect == StockEffect.Increase));
    }

    [Fact]
    public async Task Add_DoesNotAcceptTheMarkItemLostPermission()
    {
        var article = ConfigureEventArticle(ActionType.MarkItemLost);
        var container = ConfigureContainer();

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(() => Add(article, container, 1));
    }
}

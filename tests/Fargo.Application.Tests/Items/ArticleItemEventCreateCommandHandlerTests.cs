using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence;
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

namespace Fargo.Application.Tests.Items;

public class ArticleItemEventCreateCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IArticleRepository articleRepository = Substitute.For<IArticleRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IArticleItemEventRepository itemEventRepository = Substitute.For<IArticleItemEventRepository>();
    private readonly IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IItemStockHistoryRepository stockHistory = Substitute.For<IItemStockHistoryRepository>();
    private readonly TestCurrentActor currentActor = new();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 6, 7, 8, 9, TimeSpan.Zero));

    private ArticleItemEventCreateCommandHandler CreateHandler()
        => new(
            new ItemService(itemRepository),
            ActorTestFactory.Resolver(userRepository),
            articleRepository,
            itemRepository,
            itemEventRepository,
            stockHistory,
            currentActor,
            clock);

    private static Scalar Qty(double amount) => Scalar.FromAmount(amount);

    private Article ConfigureEventArticle()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Bulk sand"), ArticleTrackingMode.Event);
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));
        return article;
    }

    private Item ConfigureContainer()
    {
        var container = Item.CreateItem(Article.NewArticleContainer(new Name("Silo")));
        itemRepository.GetByGuidAsync(container.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(container));
        return container;
    }

    [Fact]
    public async Task HandleAsync_WhenMovement_ShouldRecordMovimentAndReturnGuid()
    {
        var article = ConfigureEventArticle();
        var from = ConfigureContainer();
        var to = ConfigureContainer();

        var result = await CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Moviment, Qty(50), FromItemContainerGuid: from.Guid, ToItemContainerGuid: to.Guid)));

        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(
            e => e!.Guid == result
                 && e.ArticleItemEventType == ArticleItemEventType.Moviment
                 && e.Quantity.Amount == 50
                 && e.FromItemContainerGuid == from.Guid
                 && e.ToItemContainerGuid == to.Guid));
    }

    [Fact]
    public async Task HandleAsync_WhenCreation_ShouldRecordEventAndReturnGuid()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        var result = await CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(120), ItemContainerGuid: container.Guid)));

        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(
            e => e!.Guid == result
                 && e.ArticleItemEventType == ArticleItemEventType.Creation
                 && e.Quantity.Amount == 120
                 && e.FromItemContainerGuid == null
                 && e.ToItemContainerGuid == container.Guid));
    }

    [Fact]
    public async Task HandleAsync_WhenDeletion_ShouldRecordEventAndReturnGuid()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        var result = await CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Deletion, Qty(7), ItemContainerGuid: container.Guid)));

        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(
            e => e!.Guid == result
                 && e.ArticleItemEventType == ArticleItemEventType.Deletion
                 && e.Quantity.Amount == 7
                 && e.FromItemContainerGuid == container.Guid
                 && e.ToItemContainerGuid == null));
    }

    [Theory]
    [InlineData(ArticleItemEventType.Creation)]
    [InlineData(ArticleItemEventType.Deletion)]
    public async Task HandleAsync_WhenCreationOrDeletionHasNoContainer_ShouldThrowAndNotPersist(ArticleItemEventType eventType)
    {
        var article = ConfigureEventArticle();

        await Assert.ThrowsAsync<FargoApplicationException>(() => CreateHandler().HandleAsync(
            new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, eventType, Qty(1)))));

        itemEventRepository.DidNotReceive().Add(Arg.Any<ArticleItemEvent>());
    }

    [Fact]
    public async Task HandleAsync_WhenMovementMissesASide_ShouldThrowAndNotPersist()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        await Assert.ThrowsAsync<FargoApplicationException>(() => CreateHandler().HandleAsync(
            new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Moviment, Qty(1), ToItemContainerGuid: container.Guid))));
        await Assert.ThrowsAsync<FargoApplicationException>(() => CreateHandler().HandleAsync(
            new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Moviment, Qty(1), FromItemContainerGuid: container.Guid))));

        itemEventRepository.DidNotReceive().Add(Arg.Any<ArticleItemEvent>());
    }

    [Fact]
    public async Task HandleAsync_WhenArticleIsEntityTracked_ShouldThrowAndNotPersist()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Widget"), ArticleTrackingMode.Entity);
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));
        var container = ConfigureContainer();

        await Assert.ThrowsAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(1), ItemContainerGuid: container.Guid))));

        itemEventRepository.DidNotReceive().Add(Arg.Any<ArticleItemEvent>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task HandleAsync_WhenPermissionDenied_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(Guid.NewGuid(), ArticleItemEventType.Creation, Qty(1)))));
    }

    [Fact]
    public async Task HandleAsync_WhenArticleNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var missing = Guid.NewGuid();
        articleRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(missing, ArticleItemEventType.Creation, Qty(1)))));
    }

    [Fact]
    public async Task HandleAsync_WhenContainerNotFound_ShouldThrow()
    {
        var article = ConfigureEventArticle();
        var missingContainer = Guid.NewGuid();
        itemRepository.GetByGuidAsync(missingContainer, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(1), ItemContainerGuid: missingContainer))));
    }

    [Fact]
    public async Task HandleAsync_WhenOccurredAtNotProvided_ShouldUseTheClock()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        await CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(1), ItemContainerGuid: container.Guid)));

        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e => e!.OccurredAt == clock.GetUtcNow()));
    }

    [Fact]
    public async Task HandleAsync_WhenOccurredAtProvided_ShouldKeepTheBackdatedInstant()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();
        var backdated = clock.GetUtcNow().AddDays(-3);

        await CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(1), ItemContainerGuid: container.Guid, OccurredAt: backdated)));

        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e => e!.OccurredAt == backdated));
    }

    [Fact]
    public async Task HandleAsync_ShouldRecordTheCallerAsTheActorOfTheEvent()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        await CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(1), ItemContainerGuid: container.Guid)));

        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e => e!.ActorGuid == currentActor.Guid));
    }

    [Fact]
    public async Task HandleAsync_ShouldTakeTheSharedStockLockOfTheArticle()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        await CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(1), ItemContainerGuid: container.Guid)));

        await stockHistory.Received(1).AcquireArticleStockLockAsync(article.Guid, false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenDatedBeforeTheStockHistoryHorizon_ShouldRejectAndRecordNothing()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();
        var horizon = clock.GetUtcNow().AddDays(-30);
        stockHistory.GetHorizonAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<DateTimeOffset?>(horizon));

        await Assert.ThrowsAsync<FargoApplicationException>(() => CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(1), ItemContainerGuid: container.Guid, OccurredAt: horizon.AddTicks(-1)))));

        itemEventRepository.DidNotReceive().Add(Arg.Any<ArticleItemEvent>());
    }

    [Fact]
    public async Task HandleAsync_WhenDatedAtTheStockHistoryHorizon_ShouldRecord()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();
        var horizon = clock.GetUtcNow().AddDays(-30);
        stockHistory.GetHorizonAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<DateTimeOffset?>(horizon));

        await CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(1), ItemContainerGuid: container.Guid, OccurredAt: horizon)));

        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e => e!.OccurredAt == horizon));
    }

    [Fact]
    public async Task HandleAsync_WhenAskedForAnOpeningBalance_ShouldReject()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        await Assert.ThrowsAnyAsync<Exception>(() => CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.OpeningBalance, Qty(1), ItemContainerGuid: container.Guid))));

        itemEventRepository.DidNotReceive().Add(Arg.Any<ArticleItemEvent>());
    }

    [Fact]
    public async Task HandleAsync_WithEnforceMaxMass_ShouldCheckQuantityTimesUnitMassAgainstTheDestination()
    {
        var article = ConfigureEventArticle();
        article.SetMetrics(Mass.FromKilograms(2), null, null, null);
        var silo = Item.CreateItem(Article.NewArticleContainer(new Name("Silo"), Mass.FromKilograms(100)));
        itemRepository.GetByGuidAsync(silo.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(silo));
        itemRepository.GetContentsMassAsync(silo.Guid, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsMass(Mass.FromKilograms(60), 0)));

        // 25 units of 2 kg is 50 kg, on top of 60 kg, over 100 kg.
        await Assert.ThrowsAsync<FargoCoreException>(() => CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(25), ItemContainerGuid: silo.Guid, EnforceMaxMass: true))));

        itemEventRepository.DidNotReceive().Add(Arg.Any<ArticleItemEvent>());

        // 20 units is 40 kg, exactly the room left.
        await CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(20), ItemContainerGuid: silo.Guid, EnforceMaxMass: true)));

        itemEventRepository.Received(1).Add(Arg.Any<ArticleItemEvent>());
        await itemRepository.Received(2).AcquireContainerCapacityLockAsync(silo.Guid, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WithoutEnforceMaxMass_ShouldNotWeighAnything()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        await CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(1_000_000), ItemContainerGuid: container.Guid)));

        await itemRepository.DidNotReceiveWithAnyArgs().GetContentsMassAsync(default, default);
    }

    [Fact]
    public async Task HandleAsync_WithEnforceMaxVolume_ShouldCheckQuantityTimesVolumeAgainstTheDestination()
    {
        var article = ConfigureEventArticle();
        article.SetMetrics(null, Length.FromMeters(1), Length.FromMeters(2), Length.FromMeters(1));
        var yard = Item.CreateItem(Article.NewArticleContainer(new Name("Yard"), maxVolume: Volume.FromCubicMeters(100)));
        itemRepository.GetByGuidAsync(yard.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(yard));
        itemRepository.GetDirectContentsVolumeAsync(yard.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsVolume(Volume.FromCubicMeters(60), 0)));

        // 21 units of 2 m3 is 42 m3, on top of 60 m3, over 100 m3.
        await Assert.ThrowsAsync<FargoCoreException>(() => CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(21), ItemContainerGuid: yard.Guid, EnforceMaxVolume: true))));

        itemEventRepository.DidNotReceive().Add(Arg.Any<ArticleItemEvent>());

        // 20 units is 40 m3, exactly the room left.
        await CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(20), ItemContainerGuid: yard.Guid, EnforceMaxVolume: true)));

        itemEventRepository.Received(1).Add(Arg.Any<ArticleItemEvent>());
        await itemRepository.Received(2).AcquireContainerCapacityLockAsync(yard.Guid, Arg.Any<CancellationToken>());
        await itemRepository.DidNotReceiveWithAnyArgs().GetContentsMassAsync(default, default);
    }

    [Fact]
    public async Task HandleAsync_ForLostAndFoundStock_ShouldNeedTheMarkItemLostPermissionNotCreateItem()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(() => CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Lost, Qty(1), ItemContainerGuid: container.Guid))));
        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(() => CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Found, Qty(1), ItemContainerGuid: container.Guid))));

        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MarkItemLost]);

        await CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Lost, Qty(4), ItemContainerGuid: container.Guid)));
        await CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Found, Qty(2), ItemContainerGuid: container.Guid)));

        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleItemEventType == ArticleItemEventType.Lost && e.FromItemContainerGuid == container.Guid && e.ToItemContainerGuid == null));
        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ArticleItemEventType == ArticleItemEventType.Found && e.ToItemContainerGuid == container.Guid && e.FromItemContainerGuid == null));
    }

    [Fact]
    public async Task HandleAsync_ForCreatingStock_ShouldNotAcceptTheMarkItemLostPermission()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MarkItemLost]);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(() => CreateHandler().HandleAsync(new ArticleItemEventCreateCommand(new ArticleItemEventCreateDto(article.Guid, ArticleItemEventType.Creation, Qty(1), ItemContainerGuid: container.Guid))));
    }
}
using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence;
using Fargo.Application.Tests.Common;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using NSubstitute;
using UnitsNet;

namespace Fargo.Application.Tests.Items;

public class ItemCreateCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IItemEventRepository itemEventRepository = Substitute.For<IItemEventRepository>();
    private readonly IStockEventRepository stockEventRepository = Substitute.For<IStockEventRepository>();
    private readonly IArticleRepository articleRepository = Substitute.For<IArticleRepository>();
    private readonly IPartitionRepository partitionRepository = Substitute.For<IPartitionRepository>();
    private readonly IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly TestCurrentActor currentActor = new();

    private ItemCreateCommandHandler CreateHandler()
        => new(
            new ItemService(itemRepository),
            ActorTestFactory.Resolver(userRepository),
            itemRepository,
            itemEventRepository,
            stockEventRepository,
            articleRepository,
            partitionRepository,
            currentActor,
            TimeProvider.System);

    private void AssertCreatedInside(Item container, Article article)
    {
        var created = Assert.Single(itemEventRepository.AddedEvents());
        Assert.Equal(ItemEventType.Created, created.ItemEventType);
        Assert.Equal(container.Guid, created.ToItemContainerGuid);

        var stockAdded = Assert.Single(stockEventRepository.AddedEvents());
        Assert.Equal(StockEventType.StockAdded, stockAdded.StockEventType);
        Assert.Equal(container.Guid, stockAdded.ContainerGuid);
        Assert.Equal(article.Guid, stockAdded.ArticleGuid);
        Assert.Equal(StockEffect.Increase, stockAdded.StockEffect);
        Assert.NotNull(created.CorrelationGuid);
        Assert.Equal(created.CorrelationGuid, stockAdded.CorrelationGuid);
    }

    [Fact]
    public async Task HandleAsync_WhenValid_ShouldAddItemAndAuditAndSave()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Widget"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));

        var result = await CreateHandler().HandleAsync(
            new ItemCreateCommand(new ItemCreateDto(article.Guid)));

        itemRepository.Received(1).Add(Arg.Is<Item>(i => i != null && i!.Guid == result && i.ArticleGuid == article.Guid));
        var events = itemEventRepository.AddedEvents();
        var created = Assert.Single(events);
        Assert.Equal(ItemEventType.Created, created.ItemEventType);
        Assert.Equal(result, created.ItemGuid);
        Assert.Null(created.ToItemContainerGuid);
    }

    [Fact]
    public async Task HandleAsync_WhenValidWithParentContainer_ShouldPlaceInsideContainer()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Widget"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));

        var containerArticle = Article.NewArticleContainer(new Name("Box"));
        var parentContainer = Item.CreateItem(containerArticle);
        itemRepository.GetByGuidAsync(parentContainer.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(parentContainer));

        await CreateHandler().HandleAsync(
            new ItemCreateCommand(new ItemCreateDto(article.Guid, ParentItemContainerGuid: parentContainer.Guid)));

        itemRepository.Received(1).Add(Arg.Is<Item>(i => i != null && i!.ParentItemContainerGuid == parentContainer.Guid));
        AssertCreatedInside(parentContainer, article);
    }

    [Fact]
    public async Task HandleAsync_WhenActorNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureMissingActor(userRepository, currentActor.Guid);

        await Assert.ThrowsAsync<ActorNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemCreateCommand(new ItemCreateDto(Guid.NewGuid()))));
    }

    [Fact]
    public async Task HandleAsync_WhenPermissionDenied_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemCreateCommand(new ItemCreateDto(Guid.NewGuid()))));
    }

    [Fact]
    public async Task HandleAsync_WhenArticleNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var missing = Guid.NewGuid();
        articleRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemCreateCommand(new ItemCreateDto(missing))));
    }

    [Fact]
    public async Task HandleAsync_WhenActorHasNoAccessToArticle_ShouldThrowAccessDenied()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, [ActionType.CreateItem], partitionAccesses: [Guid.NewGuid()]);
        var article = Article.NewArticle(new Name("Widget"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));

        await Assert.ThrowsAsync<ActorAccessDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemCreateCommand(new ItemCreateDto(article.Guid))));
    }

    [Fact]
    public async Task HandleAsync_WhenParentContainerIsNotAContainer_ShouldThrowDomainException()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Widget"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));

        // Parent item is backed by a non-container article -> PlaceInsideContainer throws.
        var nonContainerParent = Item.CreateItem(Article.NewArticle(new Name("Not a box")));
        itemRepository.GetByGuidAsync(nonContainerParent.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(nonContainerParent));

        var command = new ItemCreateCommand(
            new ItemCreateDto(article.Guid, ParentItemContainerGuid: nonContainerParent.Guid));

        await Assert.ThrowsAnyAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(command));

        itemRepository.DidNotReceive().Add(Arg.Any<Item>());

        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenParentContainerNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Widget"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));
        var missingParent = Guid.NewGuid();
        itemRepository.GetByGuidAsync(missingParent, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(null));

        var command = new ItemCreateCommand(
            new ItemCreateDto(article.Guid, ParentItemContainerGuid: missingParent));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_WhenArticleNotInContainerAllowList_ShouldThrowDomainException()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Widget"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));

        // The container only allows a DIFFERENT article, so placing this item must fail.
        var otherAllowed = Article.NewArticle(new Name("Allowed"));
        var containerArticle = Article.NewArticleContainer(
            new Name("Box"), allowedArticles: [(otherAllowed, null)]);
        var parentContainer = Item.CreateItem(containerArticle);
        itemRepository.GetByGuidAsync(parentContainer.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(parentContainer));

        var command = new ItemCreateCommand(
            new ItemCreateDto(article.Guid, ParentItemContainerGuid: parentContainer.Guid));

        await Assert.ThrowsAnyAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(command));

        itemRepository.DidNotReceive().Add(Arg.Any<Item>());
    }

    [Fact]
    public async Task HandleAsync_WhenArticleAllowedButMaxQuantityReached_ShouldThrowDomainException()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Widget"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));

        var containerArticle = Article.NewArticleContainer(
            new Name("Box"), allowedArticles: [(article, Scalar.FromAmount(2))]);
        var parentContainer = Item.CreateItem(containerArticle);
        itemRepository.GetByGuidAsync(parentContainer.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(parentContainer));

        // The container already holds the maximum (2) of this article.
        itemRepository.CountDirectChildrenByArticleAsync(
            parentContainer.Guid, article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(2));

        var command = new ItemCreateCommand(
            new ItemCreateDto(article.Guid, ParentItemContainerGuid: parentContainer.Guid));

        await Assert.ThrowsAnyAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(command));

        itemRepository.DidNotReceive().Add(Arg.Any<Item>());
    }

    [Fact]
    public async Task HandleAsync_WhenArticleAllowedAndUnderMaxQuantity_ShouldPlaceInsideContainer()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Widget"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));

        var containerArticle = Article.NewArticleContainer(
            new Name("Box"), allowedArticles: [(article, Scalar.FromAmount(2))]);
        var parentContainer = Item.CreateItem(containerArticle);
        itemRepository.GetByGuidAsync(parentContainer.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(parentContainer));

        // One already inside; adding a second stays within the cap of 2.
        itemRepository.CountDirectChildrenByArticleAsync(
            parentContainer.Guid, article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(1));

        await CreateHandler().HandleAsync(
            new ItemCreateCommand(new ItemCreateDto(article.Guid, ParentItemContainerGuid: parentContainer.Guid)));

        itemRepository.Received(1).Add(Arg.Is<Item>(i => i != null && i!.ParentItemContainerGuid == parentContainer.Guid));
        AssertCreatedInside(parentContainer, article);
    }

    private (Article Article, Item Container) MassSetup(double articleKg, double maxKg, double holdsKg)
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Anvil"));
        article.SetMetrics(Mass.FromKilograms(articleKg), null, null, null);
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));

        var container = Item.CreateItem(Article.NewArticleContainer(new Name("Shelf"), Mass.FromKilograms(maxKg)));
        itemRepository.GetByGuidAsync(container.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(container));
        itemRepository.GetContentsMassAsync(container.Guid, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsMass(Mass.FromKilograms(holdsKg), 0)));

        return (article, container);
    }

    [Fact]
    public async Task HandleAsync_WithoutEnforceMaxMass_ShouldOverfillWithoutChecking()
    {
        var (article, container) = MassSetup(articleKg: 50, maxKg: 10, holdsKg: 9);

        await CreateHandler().HandleAsync(
            new ItemCreateCommand(new ItemCreateDto(article.Guid, ParentItemContainerGuid: container.Guid)));

        itemRepository.Received(1).Add(Arg.Any<Item>());

        await itemRepository.DidNotReceiveWithAnyArgs().GetContentsMassAsync(default, default);

        await itemRepository.DidNotReceiveWithAnyArgs().AcquireContainerCapacityLockAsync(default);
    }

    [Fact]
    public async Task HandleAsync_WithEnforceMaxMass_WhenOverTheMaximum_ShouldRejectAndAddNothing()
    {
        var (article, container) = MassSetup(articleKg: 2, maxKg: 10, holdsKg: 9);

        await Assert.ThrowsAnyAsync<FargoCoreException>(() => CreateHandler().HandleAsync(new ItemCreateCommand(
            new ItemCreateDto(article.Guid, ParentItemContainerGuid: container.Guid, EnforceMaxMass: true))));

        itemRepository.DidNotReceive().Add(Arg.Any<Item>());

        await itemRepository.Received(1).AcquireContainerCapacityLockAsync(container.Guid, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WithEnforceMaxMass_WhenItFits_ShouldCreate()
    {
        var (article, container) = MassSetup(articleKg: 1, maxKg: 10, holdsKg: 9);

        await CreateHandler().HandleAsync(new ItemCreateCommand(
            new ItemCreateDto(article.Guid, ParentItemContainerGuid: container.Guid, EnforceMaxMass: true)));

        itemRepository.Received(1).Add(Arg.Any<Item>());
    }

    [Fact]
    public async Task HandleAsync_WithEnforceMaxVolume_ShouldCheckTheVolumeAgainstTheDestination()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Pallet"));
        article.SetMetrics(null, Length.FromMeters(1), Length.FromMeters(1), Length.FromMeters(1));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));
        var floor = Item.CreateItem(Article.NewArticleContainer(new Name("Floor"), maxVolume: Volume.FromCubicMeters(10)));
        itemRepository.GetByGuidAsync(floor.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(floor));
        itemRepository.GetDirectContentsVolumeAsync(floor.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsVolume(Volume.FromCubicMeters(9.5), 0)));

        // 1 m3 on top of 9.5 m3 is over 10 m3.
        await Assert.ThrowsAnyAsync<FargoCoreException>(() => CreateHandler().HandleAsync(new ItemCreateCommand(
            new ItemCreateDto(article.Guid, ParentItemContainerGuid: floor.Guid, EnforceMaxVolume: true))));

        itemRepository.DidNotReceive().Add(Arg.Any<Item>());

        await itemRepository.Received(1).AcquireContainerCapacityLockAsync(floor.Guid, Arg.Any<CancellationToken>());

        await itemRepository.DidNotReceiveWithAnyArgs().GetContentsMassAsync(default, default);

        // Without the flag the same request goes through and nothing is checked.
        await CreateHandler().HandleAsync(new ItemCreateCommand(
            new ItemCreateDto(article.Guid, ParentItemContainerGuid: floor.Guid)));

        itemRepository.Received(1).Add(Arg.Any<Item>());

        await itemRepository.Received(1).GetDirectContentsVolumeAsync(floor.Guid, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WithAProductionDate_ShouldKeepItOnTheItem()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Milk"));
        article.ShelfLife = TimeSpan.FromDays(7);
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Article?>(article));
        var producedAt = DateTimeOffset.UtcNow.AddDays(-3);

        await CreateHandler().HandleAsync(new ItemCreateCommand(new ItemCreateDto(article.Guid, ProducedAt: producedAt)));

        itemRepository.Received(1).Add(Arg.Is<Item>(i => i != null && i.ProducedAt == producedAt && i.ExpiresAt == producedAt.AddDays(7)));
        Assert.Contains(itemEventRepository.AddedEvents(), e => e.ItemEventType == ItemEventType.Created);
    }

    [Fact]
    public async Task HandleAsync_WithoutAProductionDate_ShouldCreateAnItemThatDoesNotExpire()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Milk"));
        article.ShelfLife = TimeSpan.FromDays(7);
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Article?>(article));

        await CreateHandler().HandleAsync(new ItemCreateCommand(new ItemCreateDto(article.Guid)));

        itemRepository.Received(1).Add(Arg.Is<Item>(i => i != null && i.ProducedAt == null && i.ExpiresAt == null));
    }

    [Fact]
    public async Task HandleAsync_WithAProductionDateInTheFuture_ShouldBeRejected_ButAFewMinutesAreTolerated()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Milk"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Article?>(article));

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => CreateHandler().HandleAsync(new ItemCreateCommand(
            new ItemCreateDto(article.Guid, ProducedAt: DateTimeOffset.UtcNow.AddHours(1)))));

        itemRepository.DidNotReceive().Add(Arg.Any<Item>());

        await CreateHandler().HandleAsync(new ItemCreateCommand(
            new ItemCreateDto(article.Guid, ProducedAt: DateTimeOffset.UtcNow.AddMinutes(1))));

        itemRepository.Received(1).Add(Arg.Any<Item>());
    }

    [Fact]
    public async Task HandleAsync_WithProducedNow_ShouldProduceTheItemAtTheInstantOfItsCreation()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Milk"));
        article.ShelfLife = TimeSpan.FromDays(7);
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Article?>(article));
        var before = DateTimeOffset.UtcNow;

        await CreateHandler().HandleAsync(new ItemCreateCommand(new ItemCreateDto(article.Guid, ProducedNow: true)));

        var after = DateTimeOffset.UtcNow;
        itemRepository.Received(1).Add(Arg.Is<Item>(i => i != null &&
            i.ProducedAt >= before && i.ProducedAt <= after && i.ExpiresAt == i.ProducedAt!.Value.AddDays(7)));

    }

    [Fact]
    public async Task HandleAsync_WithProducedNow_AndAProductionDate_ShouldBeRejected()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Milk"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Article?>(article));

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => CreateHandler().HandleAsync(new ItemCreateCommand(
            new ItemCreateDto(article.Guid, ProducedAt: DateTimeOffset.UtcNow.AddDays(-1), ProducedNow: true))));

        itemRepository.DidNotReceive().Add(Arg.Any<Item>());

        itemEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task HandleAsync_WithoutProducedNow_ShouldLeaveTheProductionDateUnknown()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Milk"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Article?>(article));

        await CreateHandler().HandleAsync(new ItemCreateCommand(new ItemCreateDto(article.Guid, ProducedNow: false)));

        itemRepository.Received(1).Add(Arg.Is<Item>(i => i != null && i.ProducedAt == null));
    }
}

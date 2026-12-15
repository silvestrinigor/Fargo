using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Articles;
using Fargo.Application.Queries.Items;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using NSubstitute;

namespace Fargo.Application.Tests.Items;

public class InventoryEventHandlingTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IItemStockHistoryRepository stockHistory = Substitute.For<IItemStockHistoryRepository>();
    private readonly TestCurrentActor currentActor = new();

    // --- Container inventory: entity + event merge -------------------------

    [Fact]
    public async Task ContainerInventory_ShouldMergeEntityAndEventCounts()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadArticle, ActionType.ReadItem]);

        var itemQueryRepository = Substitute.For<IItemQueryRepository>();
        var itemRepository = Substitute.For<IItemRepository>();

        var container = Guid.NewGuid();
        var entityArticle = Guid.NewGuid();
        var eventArticle = Guid.NewGuid();

        itemQueryRepository.ExistByGuidAsync(container, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));

        itemRepository.GetContainedDescendantGuidsAsync(container, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([container]));

        itemQueryRepository.GetInventoryInfoByGuidAsync(
                Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<ItemContainerInventoryDto>>(
                [new ItemContainerInventoryDto(entityArticle, 3)]));

        itemQueryRepository.GetEventInventoryInfoByGuidAsync(
                container, Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<bool>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<ItemContainerInventoryDto>>(
                [new ItemContainerInventoryDto(eventArticle, 12.5)]));

        var handler = new ItemContainerInventoryQueryHandler(
            ActorTestFactory.Resolver(userRepository),
            itemQueryRepository,
            itemRepository,
            stockHistory,
            currentActor);

        var result = await handler.HandleAsync(new ItemContainerInventoryByGuidQuery(container));

        Assert.NotNull(result);
        Assert.Equal(2, result!.Count);
        Assert.Contains(result, d => d.ArticleGuid == entityArticle && d.TotalCount == 3);
        Assert.Contains(result, d => d.ArticleGuid == eventArticle && d.TotalCount == 12.5);
    }

    // --- Article inventory: branch on tracking mode ------------------------

    [Fact]
    public async Task ArticleInventory_WhenEventTracked_ShouldUseEventQuery()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadArticle, ActionType.ReadItem]);

        var articleRepository = Substitute.For<IArticleQueryRepository>();
        var article = Guid.NewGuid();

        articleRepository.GetTrackingModeByGuidAsync(article, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ArticleTrackingMode?>(ArticleTrackingMode.Event));

        articleRepository.GetEventInventoryInfoByGuidAsync(
                article, Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<bool>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ArticleInventoryDto(42.0, 0)));

        var handler = new ArticleInventoryQueryHandler(
            ActorTestFactory.Resolver(userRepository),
            articleRepository,
            stockHistory,
            currentActor);

        var result = await handler.HandleAsync(new ArticleInventoryByGuidQuery(article));

        Assert.NotNull(result);
        Assert.Equal(42.0, result!.Active);
        await articleRepository.Received(1).GetEventInventoryInfoByGuidAsync(
            article, Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<bool>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ArticleInventory_WhenEntityTracked_ShouldUseItemQuery()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadArticle, ActionType.ReadItem]);

        var articleRepository = Substitute.For<IArticleQueryRepository>();
        var article = Guid.NewGuid();

        articleRepository.GetTrackingModeByGuidAsync(article, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ArticleTrackingMode?>(ArticleTrackingMode.Entity));

        articleRepository.GetInventoryInfoByGuidAsync(
                article, Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ArticleInventoryDto(7.0, 0)));

        var handler = new ArticleInventoryQueryHandler(
            ActorTestFactory.Resolver(userRepository),
            articleRepository,
            stockHistory,
            currentActor);

        var result = await handler.HandleAsync(new ArticleInventoryByGuidQuery(article));

        Assert.NotNull(result);
        Assert.Equal(7.0, result!.Active);
        await articleRepository.DidNotReceive().GetEventInventoryInfoByGuidAsync(
            Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<bool>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ArticleInventory_WhenArticleMissing_ShouldReturnNull()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadArticle, ActionType.ReadItem]);

        var articleRepository = Substitute.For<IArticleQueryRepository>();
        var article = Guid.NewGuid();

        articleRepository.GetTrackingModeByGuidAsync(article, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ArticleTrackingMode?>(null));

        var handler = new ArticleInventoryQueryHandler(
            ActorTestFactory.Resolver(userRepository),
            articleRepository,
            stockHistory,
            currentActor);

        var result = await handler.HandleAsync(new ArticleInventoryByGuidQuery(article));

        Assert.Null(result);
    }

    // --- Stock history horizon ----------------------------------------------

    [Fact]
    public async Task ArticleInventory_WhenEventTrackedAndAskedBeforeTheHorizon_ShouldReject()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadArticle]);

        var articleRepository = Substitute.For<IArticleQueryRepository>();
        var article = Guid.NewGuid();
        var horizon = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        articleRepository.GetTrackingModeByGuidAsync(article, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ArticleTrackingMode?>(ArticleTrackingMode.Event));
        stockHistory.GetHorizonAsync(article, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<DateTimeOffset?>(horizon));

        var handler = new ArticleInventoryQueryHandler(
            ActorTestFactory.Resolver(userRepository), articleRepository, stockHistory, currentActor);

        await Assert.ThrowsAnyAsync<FargoApplicationException>(
            () => handler.HandleAsync(new ArticleInventoryByGuidQuery(article, At: horizon.AddSeconds(-1))));

        // At the horizon the stock is exact.
        await handler.HandleAsync(new ArticleInventoryByGuidQuery(article, At: horizon));
    }

    [Fact]
    public async Task ContainerInventory_WhenAskedBeforeTheLatestHorizon_ShouldReject()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadItem]);

        var itemQueryRepository = Substitute.For<IItemQueryRepository>();
        var container = Guid.NewGuid();
        var horizon = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        itemQueryRepository.ExistByGuidAsync(container, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));
        stockHistory.GetLatestHorizonAsync(Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<DateTimeOffset?>(horizon));

        var handler = new ItemContainerInventoryQueryHandler(
            ActorTestFactory.Resolver(userRepository),
            itemQueryRepository,
            Substitute.For<IItemRepository>(),
            stockHistory,
            currentActor);

        await Assert.ThrowsAnyAsync<FargoApplicationException>(
            () => handler.HandleAsync(new ItemContainerInventoryByGuidQuery(container, At: horizon.AddSeconds(-1))));
    }
}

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
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using UnitsNet;

namespace Fargo.Application.Tests.Items;

public class ItemEventCreateCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IArticleRepository articleRepository = Substitute.For<IArticleRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IItemEventRepository itemEventRepository = Substitute.For<IItemEventRepository>();
    private readonly IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly TestCurrentActor currentActor = new();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 6, 7, 8, 9, TimeSpan.Zero));

    private ItemEventCreateCommandHandler CreateHandler()
        => new(
            ActorTestFactory.Resolver(userRepository),
            articleRepository,
            itemRepository,
            itemEventRepository,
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
    public async Task HandleAsync_WhenMovementReceipt_ShouldRecordMovimentAndReturnGuid()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        var result = await CreateHandler().HandleAsync(new ItemEventCreateCommand(article.Guid, new ItemEventCreateDto(ItemEventType.Moviment, Qty(50), ToItemContainerGuid: container.Guid)));

        itemEventRepository.Received(1).Add(Arg.Is<ItemEvent>(
            e => e!.Guid == result
                 && e.ItemEventType == ItemEventType.Moviment
                 && e.Quantity.Amount == 50
                 && e.ToItemContainerGuid == container.Guid));
    }

    [Fact]
    public async Task HandleAsync_WhenCreation_ShouldRecordEventAndReturnGuid()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        var result = await CreateHandler().HandleAsync(new ItemEventCreateCommand(article.Guid, new ItemEventCreateDto(ItemEventType.Creation, Qty(120), ItemContainerGuid: container.Guid)));

        itemEventRepository.Received(1).Add(Arg.Is<ItemEvent>(
            e => e!.Guid == result
                 && e.ItemEventType == ItemEventType.Creation
                 && e.Quantity.Amount == 120
                 && e.ToItemContainerGuid == container.Guid));
    }

    [Fact]
    public async Task HandleAsync_WhenDeletion_ShouldRecordEventAndReturnGuid()
    {
        var article = ConfigureEventArticle();

        var result = await CreateHandler().HandleAsync(new ItemEventCreateCommand(article.Guid, new ItemEventCreateDto(ItemEventType.Deletion, Qty(7))));

        itemEventRepository.Received(1).Add(Arg.Is<ItemEvent>(
            e => e!.Guid == result
                 && e.ItemEventType == ItemEventType.Deletion
                 && e.Quantity.Amount == 7
                 && e.FromNoContainer
                 && e.ToNoContainer));
    }

    [Fact]
    public async Task HandleAsync_WhenArticleIsEntityTracked_ShouldThrowAndNotPersist()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var article = Article.NewArticle(new Name("Widget"), ArticleTrackingMode.Entity);
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));

        await Assert.ThrowsAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(new ItemEventCreateCommand(article.Guid, new ItemEventCreateDto(ItemEventType.Creation, Qty(1)))));

        itemEventRepository.DidNotReceive().Add(Arg.Any<ItemEvent>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenPermissionDenied_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemEventCreateCommand(Guid.NewGuid(), new ItemEventCreateDto(ItemEventType.Creation, Qty(1)))));
    }

    [Fact]
    public async Task HandleAsync_WhenArticleNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateItem]);
        var missing = Guid.NewGuid();
        articleRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemEventCreateCommand(missing, new ItemEventCreateDto(ItemEventType.Creation, Qty(1)))));
    }

    [Fact]
    public async Task HandleAsync_WhenContainerNotFound_ShouldThrow()
    {
        var article = ConfigureEventArticle();
        var missingContainer = Guid.NewGuid();
        itemRepository.GetByGuidAsync(missingContainer, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Item?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemEventCreateCommand(article.Guid, new ItemEventCreateDto(ItemEventType.Creation, Qty(1), ItemContainerGuid: missingContainer))));
    }

    [Fact]
    public async Task HandleAsync_WhenOccurredAtNotProvided_ShouldUseTheClock()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        await CreateHandler().HandleAsync(new ItemEventCreateCommand(article.Guid, new ItemEventCreateDto(ItemEventType.Creation, Qty(1), ItemContainerGuid: container.Guid)));

        itemEventRepository.Received(1).Add(Arg.Is<ItemEvent>(e => e!.OccurredAt == clock.GetUtcNow()));
    }

    [Fact]
    public async Task HandleAsync_WhenOccurredAtProvided_ShouldKeepTheBackdatedInstant()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();
        var backdated = clock.GetUtcNow().AddDays(-3);

        await CreateHandler().HandleAsync(new ItemEventCreateCommand(article.Guid, new ItemEventCreateDto(ItemEventType.Creation, Qty(1), ItemContainerGuid: container.Guid, OccurredAt: backdated)));

        itemEventRepository.Received(1).Add(Arg.Is<ItemEvent>(e => e!.OccurredAt == backdated));
    }

    [Fact]
    public async Task HandleAsync_ShouldRecordTheCallerAsTheActorOfTheEvent()
    {
        var article = ConfigureEventArticle();
        var container = ConfigureContainer();

        await CreateHandler().HandleAsync(new ItemEventCreateCommand(
            article.Guid,
            new ItemEventCreateDto(ItemEventType.Creation, Qty(1), ItemContainerGuid: container.Guid)));

        itemEventRepository.Received(1).Add(Arg.Is<ItemEvent>(e => e!.ActorGuid == currentActor.Guid));
    }
}
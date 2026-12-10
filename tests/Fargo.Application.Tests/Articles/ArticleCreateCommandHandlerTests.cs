using Fargo.Application.Commands.Articles;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Persistence;
using Fargo.Application.Tests.Common;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using NSubstitute;
using UnitsNet;

namespace Fargo.Application.Tests.Articles;

public class ArticleCreateCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IArticleRepository articleRepository = Substitute.For<IArticleRepository>();
    private readonly IPartitionRepository partitionRepository = Substitute.For<IPartitionRepository>();
    private readonly IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly TestCurrentActor currentActor = new();
    private readonly IArticleEventRepository articleEventRepository = Substitute.For<IArticleEventRepository>();

    private ArticleCreateCommandHandler CreateHandler()
        => new(
            new ArticleService(articleRepository),
            ActorTestFactory.Resolver(userRepository),
            articleRepository,
            partitionRepository,
            currentActor,
            articleEventRepository,
            TimeProvider.System);

    private static ArticleCreateCommand DefaultCommand()
        => new(new ArticleCreateDto(new Name("Widget")));

    [Fact]
    public async Task HandleAsync_WhenValid_ShouldAddArticleAndAuditAndSave()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);

        var result = await CreateHandler().HandleAsync(DefaultCommand());

        articleRepository.Received(1).Add(Arg.Is<Article>(a => a!.Guid == result));
    }

    [Fact]
    public async Task HandleAsync_WhenTrackingModeNotSpecified_ShouldCreateEntityTrackedArticle()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);

        await CreateHandler().HandleAsync(DefaultCommand());

        articleRepository.Received(1).Add(
            Arg.Is<Article>(a => a!.TrackingMode == ArticleTrackingMode.Entity));
    }

    [Fact]
    public async Task HandleAsync_WhenTrackingModeIsEvent_ShouldCreateEventTrackedArticle()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);

        var command = new ArticleCreateCommand(new ArticleCreateDto(
            new Name("Bulk sand"),
            TrackingMode: ArticleTrackingMode.Event));

        await CreateHandler().HandleAsync(command);

        articleRepository.Received(1).Add(
            Arg.Is<Article>(a =>
                a!.TrackingMode == ArticleTrackingMode.Event &&
                a.ArticleType == ArticleType.Default));
    }

    [Fact]
    public async Task HandleAsync_WhenActorNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureMissingActor(userRepository, currentActor.Guid);

        await Assert.ThrowsAsync<ActorNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(DefaultCommand()));
    }

    [Fact]
    public async Task HandleAsync_WhenPermissionDenied_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(DefaultCommand()));
    }

    [Fact]
    public async Task HandleAsync_WhenVariationArticleNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);
        var missing = Guid.NewGuid();
        articleRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(null));

        var command = new ArticleCreateCommand(new ArticleCreateDto(
            new Name("Variant"),
            ArticleType: ArticleType.Variation,
            Variation: new ArticleVariationDto(missing)));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_WhenActorHasNoAccessToFromArticle_ShouldThrowAccessDenied()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, [ActionType.CreateArticle], partitionAccesses: [Guid.NewGuid()]);
        var fromArticle = Article.NewArticle(new Name("Base"));
        articleRepository.GetByGuidAsync(fromArticle.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(fromArticle));

        var command = new ArticleCreateCommand(new ArticleCreateDto(
            new Name("Variant"),
            ArticleType: ArticleType.Variation,
            Variation: new ArticleVariationDto(fromArticle.Guid)));

        await Assert.ThrowsAsync<ActorAccessDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_WhenVariationConfigurationMissing_ShouldThrowApplicationException()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);

        var command = new ArticleCreateCommand(new ArticleCreateDto(
            new Name("Variant"),
            ArticleType: ArticleType.Variation,
            Variation: null));

        await Assert.ThrowsAsync<FargoApplicationException>(
            () => CreateHandler().HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_WhenContainerWithAllowedArticles_ShouldResolveAndAttachThem()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);

        var allowed = Article.NewArticle(new Name("Allowed"));
        articleRepository.GetByGuidAsync(allowed.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(allowed));

        var command = new ArticleCreateCommand(new ArticleCreateDto(
            new Name("Crate"),
            ArticleType: ArticleType.Container,
            Container: new ArticleContainerDto(
                MaxMass: null,
                AllowedArticles: [new ArticleContainerAllowedArticleDto(allowed.Guid, Scalar.FromAmount(10))])));

        await CreateHandler().HandleAsync(command);

        articleRepository.Received(1).Add(
            Arg.Is<Article>(a =>
                a!.ArticleType == ArticleType.Container &&
                a.Container!.AllowedArticles.Count == 1 &&
                a.Container.AllowedArticles.Single().AllowedArticleGuid == allowed.Guid &&
                a.Container.AllowedArticles.Single().MaxQuantity!.Value.Value == 10));
    }

    [Fact]
    public async Task HandleAsync_WhenContainerWithMaximums_ShouldKeepTheMaximumMassAndTheMaximumVolume()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);

        var command = new ArticleCreateCommand(new ArticleCreateDto(
            new Name("Floor"),
            ArticleType: ArticleType.Container,
            Container: new ArticleContainerDto(
                MaxMass: Mass.FromKilograms(500),
                MaxVolume: Volume.FromCubicMeters(12))));

        await CreateHandler().HandleAsync(command);

        articleRepository.Received(1).Add(
            Arg.Is<Article>(a =>
                a!.Container!.MaxMass == Mass.FromKilograms(500) &&
                a.Container.MaxVolume == Volume.FromCubicMeters(12)));
    }

    [Fact]
    public async Task HandleAsync_WhenContainerAllowedArticleNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);
        var missing = Guid.NewGuid();
        articleRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(null));

        var command = new ArticleCreateCommand(new ArticleCreateDto(
            new Name("Crate"),
            ArticleType: ArticleType.Container,
            Container: new ArticleContainerDto(
                AllowedArticles: [new ArticleContainerAllowedArticleDto(missing, Scalar.FromAmount(1))])));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_WhenActorHasNoAccessToAllowedArticle_ShouldThrowAccessDenied()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, [ActionType.CreateArticle], partitionAccesses: [Guid.NewGuid()]);
        var allowed = Article.NewArticle(new Name("Allowed"));
        articleRepository.GetByGuidAsync(allowed.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(allowed));

        var command = new ArticleCreateCommand(new ArticleCreateDto(
            new Name("Crate"),
            ArticleType: ArticleType.Container,
            Container: new ArticleContainerDto(
                AllowedArticles: [new ArticleContainerAllowedArticleDto(allowed.Guid, Scalar.FromAmount(1))])));

        await Assert.ThrowsAsync<ActorAccessDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_WhenExternalIdAlreadyAssigned_ShouldThrowDomainException()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);
        var externalId = new ExternalId("0000000000000");
        articleRepository.ExistsByExternalIdAsync(externalId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));

        var command = new ArticleCreateCommand(new ArticleCreateDto(
            new Name("Widget"),
            ExternalId: externalId));

        await Assert.ThrowsAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(command));

        articleRepository.DidNotReceive().Add(Arg.Any<Article>());

        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenUnitValueScoreProvided_ShouldStoreIt()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);

        await CreateHandler().HandleAsync(
            new ArticleCreateCommand(new ArticleCreateDto(new Name("Widget"), UnitValueScore: new UnitValueScore(7))));

        articleRepository.Received(1).Add(Arg.Is<Article>(a => a!.UnitValueScore == new UnitValueScore(7)));
    }

    [Fact]
    public async Task HandleAsync_WhenUnitValueScoreNotProvided_ShouldLeaveItNull()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);

        await CreateHandler().HandleAsync(DefaultCommand());

        articleRepository.Received(1).Add(Arg.Is<Article>(a => a!.UnitValueScore == null));
    }

    [Fact]
    public async Task HandleAsync_ShouldRecordACreatedEventWithTheCaller()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);

        var result = await CreateHandler().HandleAsync(DefaultCommand());

        articleEventRepository.Received(1).Add(Arg.Is<ArticleEvent>(e =>
            e!.ArticleGuid == result
            && e.ArticleEventType == ArticleEventType.Created
            && e.ActorGuid == currentActor.Guid));
    }

    [Fact]
    public async Task HandleAsync_WhenVariationOmitsTrackingMode_InheritsTheSourceMode()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);
        var source = Article.NewArticle(new Name("Bulk"), ArticleTrackingMode.Event);
        articleRepository.GetByGuidAsync(source.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(source));

        var command = new ArticleCreateCommand(new ArticleCreateDto(
            new Name("Variant"),
            ArticleType: ArticleType.Variation,
            Variation: new ArticleVariationDto(source.Guid)));

        await CreateHandler().HandleAsync(command);

        articleRepository.Received(1).Add(
            Arg.Is<Article>(a => a!.TrackingMode == ArticleTrackingMode.Event));
    }

    [Fact]
    public async Task HandleAsync_WhenVariationTrackingModeDiffersFromSource_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);
        var source = Article.NewArticle(new Name("Bulk"), ArticleTrackingMode.Event);
        articleRepository.GetByGuidAsync(source.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(source));

        var command = new ArticleCreateCommand(new ArticleCreateDto(
            new Name("Variant"),
            ArticleType: ArticleType.Variation,
            Variation: new ArticleVariationDto(source.Guid),
            TrackingMode: ArticleTrackingMode.Entity));

        await Assert.ThrowsAsync<FargoApplicationException>(
            () => CreateHandler().HandleAsync(command));
    }
}

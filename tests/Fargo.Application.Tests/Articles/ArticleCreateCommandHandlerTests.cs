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

    private ArticleCreateCommandHandler DefaultHandler()
        => new(Service(), Resolver(), articleRepository, partitionRepository, currentActor, articleEventRepository, TimeProvider.System);

    private ArticleCreateVariationCommandHandler VariationHandler()
        => new(Service(), Resolver(), articleRepository, partitionRepository, currentActor, articleEventRepository, TimeProvider.System);

    private ArticleCreatePackCommandHandler PackHandler()
        => new(Service(), Resolver(), articleRepository, partitionRepository, currentActor, articleEventRepository, TimeProvider.System);

    private ArticleCreateKitCommandHandler KitHandler()
        => new(Service(), Resolver(), articleRepository, partitionRepository, currentActor, articleEventRepository, TimeProvider.System);

    private ArticleCreateContainerCommandHandler ContainerHandler()
        => new(Service(), Resolver(), articleRepository, partitionRepository, currentActor, articleEventRepository, TimeProvider.System);

    private ArticleService Service() => new(articleRepository);

    private IActorRepository Resolver() => ActorTestFactory.Resolver(userRepository);

    private void Allow() => ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle]);

    private Article Known(Article article)
    {
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Article?>(article));

        return article;
    }

    private static ArticleCreateCommand DefaultCommand()
        => new(new ArticleCreateDto(new Name("Widget")));

    // Default partitions

    private Partition KnownPartition()
    {
        var partition = Partition.CreatePartition(new Name("Y"), Partition.CreateGlobalPartition(new Name("Global")));

        partitionRepository.GetByGuidAsync(partition.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Partition?>(partition));

        return partition;
    }

    [Fact]
    public async Task Default_WhenNoPartitionsGiven_ShouldAddArticleToGrantedPartitionAndGlobal()
    {
        var partition = KnownPartition();

        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, [ActionType.CreateArticle],
            partitionAccesses: [FargoCoreWellKnowGuids.GlobalPartitionGuid, partition.Guid]);

        await DefaultHandler().HandleAsync(DefaultCommand());

        articleRepository.Received(1).Add(Arg.Is<Article>(a =>
            a!.PartitionGuids.Count == 2
            && a.PartitionGuids.Contains(partition.Guid)
            && a.PartitionGuids.Contains(FargoCoreWellKnowGuids.GlobalPartitionGuid)));
    }

    [Fact]
    public async Task Default_WhenNoPartitionsGivenAndOnlyGlobalGranted_ShouldAddArticleToGlobalOnly()
    {
        Allow();

        await DefaultHandler().HandleAsync(DefaultCommand());

        articleRepository.Received(1).Add(Arg.Is<Article>(a =>
            a!.PartitionGuids.Count == 1 && a.PartitionGuids.Contains(FargoCoreWellKnowGuids.GlobalPartitionGuid)));
    }

    [Fact]
    public async Task Default_WhenNoPartitionsGivenAndNoneGranted_ShouldThrowAndNotAdd()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, [ActionType.CreateArticle], partitionAccesses: []);

        await Assert.ThrowsAsync<ActorWithoutPartitionAccessFargoApplicationException>(
            () => DefaultHandler().HandleAsync(DefaultCommand()));

        articleRepository.DidNotReceive().Add(Arg.Any<Article>());
    }

    [Fact]
    public async Task Default_WhenPartitionsGiven_ShouldNotUseGrantedPartitions()
    {
        var granted = KnownPartition();
        var requested = KnownPartition();

        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, [ActionType.CreateArticle],
            partitionAccesses: [FargoCoreWellKnowGuids.GlobalPartitionGuid, granted.Guid, requested.Guid]);

        await DefaultHandler().HandleAsync(new ArticleCreateCommand(
            new ArticleCreateDto(new Name("Widget"), PartitionsToAdd: [requested.Guid])));

        articleRepository.Received(1).Add(Arg.Is<Article>(a => a!.PartitionGuids.Contains(requested.Guid) && !a.PartitionGuids.Contains(granted.Guid)));
    }

    // Default

    [Fact]
    public async Task Default_WhenValid_ShouldAddArticle()
    {
        Allow();

        var result = await DefaultHandler().HandleAsync(DefaultCommand());

        articleRepository.Received(1).Add(Arg.Is<Article>(a => a!.Guid == result && a.ArticleType == ArticleType.Default));
    }

    [Fact]
    public async Task Default_WhenTrackingModeNotSpecified_ShouldBeEntityTracked()
    {
        Allow();

        await DefaultHandler().HandleAsync(DefaultCommand());

        articleRepository.Received(1).Add(Arg.Is<Article>(a => a!.TrackingMode == ArticleTrackingMode.Entity));
    }

    [Fact]
    public async Task Default_WhenTrackingModeIsEvent_ShouldBeEventTracked()
    {
        Allow();

        await DefaultHandler().HandleAsync(new ArticleCreateCommand(
            new ArticleCreateDto(new Name("Bulk sand"), TrackingMode: ArticleTrackingMode.Event)));

        articleRepository.Received(1).Add(Arg.Is<Article>(a =>
            a!.TrackingMode == ArticleTrackingMode.Event && a.ArticleType == ArticleType.Default));
    }

    [Fact]
    public async Task Default_WhenActorNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureMissingActor(userRepository, currentActor.Guid);

        await Assert.ThrowsAsync<ActorNotFoundFargoApplicationException>(() => DefaultHandler().HandleAsync(DefaultCommand()));
    }

    [Fact]
    public async Task Default_WhenPermissionDenied_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(() => DefaultHandler().HandleAsync(DefaultCommand()));
    }

    [Fact]
    public async Task Default_WhenExternalIdAlreadyAssigned_ShouldThrowAndNotAdd()
    {
        Allow();

        var externalId = new ExternalId("0000000000000");
        articleRepository.ExistsByExternalIdAsync(externalId, Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));

        await Assert.ThrowsAnyAsync<FargoCoreException>(() => DefaultHandler().HandleAsync(
            new ArticleCreateCommand(new ArticleCreateDto(new Name("Widget"), ExternalId: externalId))));

        articleRepository.DidNotReceive().Add(Arg.Any<Article>());

        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Default_WhenUnitValueScoreProvided_ShouldStoreIt()
    {
        Allow();

        await DefaultHandler().HandleAsync(new ArticleCreateCommand(
            new ArticleCreateDto(new Name("Widget"), UnitValueScore: new UnitValueScore(7))));

        articleRepository.Received(1).Add(Arg.Is<Article>(a => a!.UnitValueScore == new UnitValueScore(7)));
    }

    [Fact]
    public async Task Default_ShouldRecordACreatedEventWithTheCaller()
    {
        Allow();

        var result = await DefaultHandler().HandleAsync(DefaultCommand());

        articleEventRepository.Received(1).Add(Arg.Is<ArticleEvent>(e =>
            e!.ArticleGuid == result && e.ArticleEventType == ArticleEventType.Created && e.ActorGuid == currentActor.Guid));
    }

    // Variation

    [Fact]
    public async Task Variation_ShouldBeTrackedLikeItsSource()
    {
        Allow();

        var source = Known(Article.NewArticle(new Name("Bulk"), ArticleTrackingMode.Event));

        await VariationHandler().HandleAsync(new ArticleCreateVariationCommand(
            new ArticleCreateVariationDto(new Name("Variant"), source.Guid)));

        articleRepository.Received(1).Add(Arg.Is<Article>(a =>
            a!.ArticleType == ArticleType.Variation && a.TrackingMode == ArticleTrackingMode.Event));
    }

    [Fact]
    public async Task Variation_WhenSourceNotFound_ShouldThrow()
    {
        Allow();

        var missing = Guid.NewGuid();
        articleRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Article?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(() => VariationHandler().HandleAsync(
            new ArticleCreateVariationCommand(new ArticleCreateVariationDto(new Name("Variant"), missing))));
    }

    [Fact]
    public async Task Variation_WhenNoAccessToSource_ShouldThrowAccessDenied()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle], partitionAccesses: [Guid.NewGuid()]);

        var source = Known(Article.NewArticle(new Name("Base")));

        await Assert.ThrowsAsync<ActorAccessDeniedFargoApplicationException>(() => VariationHandler().HandleAsync(
            new ArticleCreateVariationCommand(new ArticleCreateVariationDto(new Name("Variant"), source.Guid))));
    }

    // Pack

    [Fact]
    public async Task Pack_ShouldBeCreatedFromItsSource()
    {
        Allow();

        var source = Known(Article.NewArticle(new Name("Can")));

        await PackHandler().HandleAsync(new ArticleCreatePackCommand(
            new ArticleCreatePackDto(new Name("6-pack"), source.Guid, Scalar.FromAmount(6))));

        articleRepository.Received(1).Add(Arg.Is<Article>(a =>
            a!.ArticleType == ArticleType.Pack && a.Pack!.FromArticleGuid == source.Guid && a.Pack.Quantity.Value == 6));
    }

    // Kit

    [Fact]
    public async Task Kit_ShouldBeCreatedFromItsComponents()
    {
        Allow();

        var screw = Known(Article.NewArticle(new Name("Screw")));
        var plate = Known(Article.NewArticle(new Name("Plate")));

        await KitHandler().HandleAsync(new ArticleCreateKitCommand(new ArticleCreateKitDto(
            new Name("Bracket kit"),
            [new ArticleKitComponentDto(screw.Guid, Scalar.FromAmount(2)), new ArticleKitComponentDto(plate.Guid, Scalar.FromAmount(1))])));

        articleRepository.Received(1).Add(Arg.Is<Article>(a =>
            a!.ArticleType == ArticleType.Kit && a.KitComponents.Count == 2));
    }

    [Fact]
    public async Task Kit_WithNoComponents_ShouldThrow()
    {
        Allow();

        await Assert.ThrowsAnyAsync<FargoApplicationException>(() => KitHandler().HandleAsync(
            new ArticleCreateKitCommand(new ArticleCreateKitDto(new Name("Empty kit"), []))));
    }

    [Fact]
    public async Task Kit_WhenAComponentNotFound_ShouldThrow()
    {
        Allow();

        var missing = Guid.NewGuid();
        articleRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Article?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(() => KitHandler().HandleAsync(
            new ArticleCreateKitCommand(new ArticleCreateKitDto(new Name("Kit"), [new ArticleKitComponentDto(missing, Scalar.FromAmount(1))]))));
    }

    // Container

    [Fact]
    public async Task Container_WithAllowedArticles_ShouldResolveAndAttachThem()
    {
        Allow();

        var allowed = Known(Article.NewArticle(new Name("Allowed")));

        await ContainerHandler().HandleAsync(new ArticleCreateContainerCommand(new ArticleCreateContainerDto(
            new Name("Crate"),
            AllowedArticles: [new ArticleContainerAllowedArticleDto(allowed.Guid, Scalar.FromAmount(10))])));

        articleRepository.Received(1).Add(Arg.Is<Article>(a =>
            a!.ArticleType == ArticleType.Container &&
            a.Container!.AllowedArticles.Count == 1 &&
            a.Container.AllowedArticles.Single().AllowedArticleGuid == allowed.Guid &&
            a.Container.AllowedArticles.Single().MaxQuantity!.Value.Value == 10));
    }

    [Fact]
    public async Task Container_WithMaximums_ShouldKeepTheMaximumMassAndVolume()
    {
        Allow();

        await ContainerHandler().HandleAsync(new ArticleCreateContainerCommand(new ArticleCreateContainerDto(
            new Name("Floor"), MaxMass: Mass.FromKilograms(500), MaxVolume: Volume.FromCubicMeters(12))));

        articleRepository.Received(1).Add(Arg.Is<Article>(a =>
            a!.Container!.MaxMass == Mass.FromKilograms(500) && a.Container.MaxVolume == Volume.FromCubicMeters(12)));
    }

    [Fact]
    public async Task Container_WhenAllowedArticleNotFound_ShouldThrow()
    {
        Allow();

        var missing = Guid.NewGuid();
        articleRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Article?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(() => ContainerHandler().HandleAsync(
            new ArticleCreateContainerCommand(new ArticleCreateContainerDto(
                new Name("Crate"), AllowedArticles: [new ArticleContainerAllowedArticleDto(missing, Scalar.FromAmount(1))]))));
    }

    [Fact]
    public async Task Container_WhenNoAccessToAllowedArticle_ShouldThrowAccessDenied()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateArticle], partitionAccesses: [Guid.NewGuid()]);

        var allowed = Known(Article.NewArticle(new Name("Allowed")));

        await Assert.ThrowsAsync<ActorAccessDeniedFargoApplicationException>(() => ContainerHandler().HandleAsync(
            new ArticleCreateContainerCommand(new ArticleCreateContainerDto(
                new Name("Crate"), AllowedArticles: [new ArticleContainerAllowedArticleDto(allowed.Guid, Scalar.FromAmount(1))]))));
    }
}

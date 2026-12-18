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
using Fargo.Core.Events;
using Fargo.Core.Informations;
using NSubstitute;

namespace Fargo.Application.Tests.Articles;

public class ArticleUpdateCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IArticleRepository articleRepository = Substitute.For<IArticleRepository>();
    private readonly IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly TestCurrentActor currentActor = new();
    private readonly IArticleEventRepository articleEventRepository = Substitute.For<IArticleEventRepository>();

    private ArticleUpdateCommandHandler CreateHandler()
        => new(
            ActorTestFactory.Resolver(userRepository),
            new ArticleService(articleRepository),
            articleRepository,
            currentActor,
            articleEventRepository,
            TimeProvider.System);

    [Fact]
    public async Task HandleAsync_WhenValid_ShouldUpdateArticleAndAuditAndSave()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditArticle]);
        var article = Article.NewArticle(new Name("Widget"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));

        var command = new ArticleUpdateCommand(article.Guid, new ArticleUpdateDto(Name: new Name("Renamed")));

        await CreateHandler().HandleAsync(command);

        Assert.Equal(new Name("Renamed"), article.Name);
    }

    [Fact]
    public async Task HandleAsync_WhenActorNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureMissingActor(userRepository, currentActor.Guid);

        await Assert.ThrowsAsync<ActorNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ArticleUpdateCommand(Guid.NewGuid(), new ArticleUpdateDto())));
    }

    [Fact]
    public async Task HandleAsync_WhenPermissionDenied_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ArticleUpdateCommand(Guid.NewGuid(), new ArticleUpdateDto())));
    }

    [Fact]
    public async Task HandleAsync_WhenArticleNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditArticle]);
        var missing = Guid.NewGuid();
        articleRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ArticleUpdateCommand(missing, new ArticleUpdateDto())));
    }

    [Fact]
    public async Task HandleAsync_WhenActorHasNoPartitionAccess_ShouldThrowAccessDenied()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, [ActionType.EditArticle], partitionAccesses: [Guid.NewGuid()]);
        var article = Article.NewArticle(new Name("Widget"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));

        await Assert.ThrowsAsync<ActorAccessDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ArticleUpdateCommand(article.Guid, new ArticleUpdateDto())));
    }

    [Fact]
    public async Task HandleAsync_WhenExternalIdAlreadyAssigned_ShouldThrowDomainException()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditArticle]);
        var article = Article.NewArticle(new Name("Widget"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));
        var externalId = new ExternalId("0000000000000");
        articleRepository.ExistsByExternalIdAsync(externalId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));

        var command = new ArticleUpdateCommand(
            article.Guid, new ArticleUpdateDto(ExternalId: externalId));

        await Assert.ThrowsAnyAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(command));

        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private Article ConfigureArticle()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditArticle]);
        var article = Article.NewArticle(new Name("Widget"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));
        return article;
    }

    [Fact]
    public async Task HandleAsync_WhenUnitValueScoreProvided_ShouldSetIt()
    {
        var article = ConfigureArticle();

        await CreateHandler().HandleAsync(
            new ArticleUpdateCommand(article.Guid, new ArticleUpdateDto(UnitValueScore: new UnitValueScore(4))));

        Assert.Equal(new UnitValueScore(4), article.UnitValueScore);
    }

    [Fact]
    public async Task HandleAsync_WhenUnitValueScoreNotProvided_ShouldKeepIt()
    {
        var article = ConfigureArticle();
        article.SetUnitValueScore(new UnitValueScore(9));

        await CreateHandler().HandleAsync(
            new ArticleUpdateCommand(article.Guid, new ArticleUpdateDto(Name: new Name("Renamed"))));

        Assert.Equal(new UnitValueScore(9), article.UnitValueScore);
    }

    [Fact]
    public async Task HandleAsync_WhenRemoveUnitValueScore_ShouldClearItEvenIfAValueIsGiven()
    {
        var article = ConfigureArticle();
        article.SetUnitValueScore(new UnitValueScore(9));

        await CreateHandler().HandleAsync(new ArticleUpdateCommand(
            article.Guid, new ArticleUpdateDto(UnitValueScore: new UnitValueScore(3), RemoveUnitValueScore: true)));

        Assert.Null(article.UnitValueScore);
    }

    [Fact]
    public async Task HandleAsync_ShouldRecordAnEditedEventNamingOnlyTheChangedFields()
    {
        var article = ConfigureArticle();

        await CreateHandler().HandleAsync(new ArticleUpdateCommand(
            article.Guid,
            new ArticleUpdateDto(Name: new Name("Renamed"), UnitValueScore: new UnitValueScore(4), RemoveShelfLife: true)));

        articleEventRepository.Received(1).Add(Arg.Is<ArticleEvent>(e => e != null &&
            e!.ArticleGuid == article.Guid
            && e.ArticleEventType == ArticleEventType.Edited
            && e.ActorGuid == currentActor.Guid
            && e.ChangedFields.SequenceEqual(new[] { "name", "shelfLife", "unitValueScore" })));
    }

    [Fact]
    public async Task HandleAsync_WhenNothingChanges_ShouldRecordNoEvent()
    {
        var article = ConfigureArticle();

        await CreateHandler().HandleAsync(new ArticleUpdateCommand(article.Guid, new ArticleUpdateDto()));

        articleEventRepository.DidNotReceive().Add(Arg.Any<ArticleEvent>());
    }

    [Fact]
    public async Task HandleAsync_ShouldSetAndClearTheColorAndRecordIt()
    {
        var article = ConfigureArticle();

        await CreateHandler().HandleAsync(new ArticleUpdateCommand(
            article.Guid, new ArticleUpdateDto(Color: System.Drawing.Color.FromArgb(0x1A, 0x2B, 0x3C))));

        Assert.Equal(System.Drawing.Color.FromArgb(0x1A, 0x2B, 0x3C).ToArgb(), article.Color!.Value.ToArgb());
        articleEventRepository.Received(1).Add(Arg.Is<ArticleEvent>(e => e != null && e.ChangedFields.SequenceEqual(new[] { "color" })));

        await CreateHandler().HandleAsync(new ArticleUpdateCommand(
            article.Guid, new ArticleUpdateDto(Color: System.Drawing.Color.Red, RemoveColor: true)));

        Assert.Null(article.Color);
    }
}

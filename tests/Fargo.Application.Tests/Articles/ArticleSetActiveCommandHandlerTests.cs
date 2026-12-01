using Fargo.Application.Commands.Articles;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Informations;
using NSubstitute;

namespace Fargo.Application.Tests.Articles;

public class ArticleSetActiveCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IArticleRepository articleRepository = Substitute.For<IArticleRepository>();
    private readonly TestCurrentActor currentActor = new();

    private ArticleSetActiveCommandHandler CreateHandler()
        => new(ActorTestFactory.Resolver(userRepository), articleRepository, currentActor);

    private Article ConfigureArticle(params ActionType[] permissions)
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions);
        var article = Article.NewArticle(new Name("Widget"));
        articleRepository.GetByGuidAsync(article.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Article?>(article));
        return article;
    }

    [Fact]
    public async Task HandleAsync_WhenDeactivating_ShouldDeactivateTheArticle()
    {
        var article = ConfigureArticle(ActionType.ActivateArticle);

        await CreateHandler().HandleAsync(new ArticleSetActiveCommand(article.Guid, false));

        Assert.False(article.IsActive);
    }

    [Fact]
    public async Task HandleAsync_WhenActivating_ShouldActivateTheArticle()
    {
        var article = ConfigureArticle(ActionType.ActivateArticle);
        article.Deactivate();

        await CreateHandler().HandleAsync(new ArticleSetActiveCommand(article.Guid, true));

        Assert.True(article.IsActive);
    }

    [Fact]
    public async Task HandleAsync_WhenOnlyEditPermission_ShouldThrow()
    {
        var article = ConfigureArticle(ActionType.EditArticle);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ArticleSetActiveCommand(article.Guid, false)));

        Assert.True(article.IsActive);
    }

    [Fact]
    public async Task HandleAsync_WhenArticleMissing_ShouldThrow()
    {
        ConfigureArticle(ActionType.ActivateArticle);

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ArticleSetActiveCommand(Guid.NewGuid(), false)));
    }
}
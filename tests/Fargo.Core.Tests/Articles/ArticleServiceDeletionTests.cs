using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Informations;
using NSubstitute;

namespace Fargo.Core.Tests.Articles;

public class ArticleServiceDeletionTests
{
    private readonly IArticleRepository repository = Substitute.For<IArticleRepository>();

    private ArticleService Service => new(repository);

    [Fact]
    public async Task EntityTrackedArticleWithItems_CannotBeDeleted()
    {
        var article = Article.NewArticle(new Name("Widget"));
        repository.HasItemsAssociatedAsync(article.Guid, Arg.Any<CancellationToken>()).Returns(true);

        await Assert.ThrowsAnyAsync<FargoCoreException>(() => Service.ValidateArticleCanBeDeletedAsync(article));
    }

    [Fact]
    public async Task EntityTrackedArticleWithoutItems_CanBeDeleted()
    {
        var article = Article.NewArticle(new Name("Widget"));

        await Service.ValidateArticleCanBeDeletedAsync(article);
    }

    [Fact]
    public async Task EventTrackedArticle_CanBeDeletedWithoutCheckingItems()
    {
        var article = Article.NewArticle(new Name("Sand"), ArticleTrackingMode.Event);
        repository.HasItemsAssociatedAsync(article.Guid, Arg.Any<CancellationToken>()).Returns(true);

        await Service.ValidateArticleCanBeDeletedAsync(article);

        await repository.DidNotReceiveWithAnyArgs().HasItemsAssociatedAsync(default, default);
    }

    [Fact]
    public async Task ArticleThatAnotherArticleDependsOn_CannotBeDeleted()
    {
        var article = Article.NewArticle(new Name("Sand"), ArticleTrackingMode.Event);
        repository.IsDependencyOfAnotherArticleAsync(article.Guid, Arg.Any<CancellationToken>()).Returns(true);

        await Assert.ThrowsAnyAsync<FargoCoreException>(() => Service.ValidateArticleCanBeDeletedAsync(article));
    }
}

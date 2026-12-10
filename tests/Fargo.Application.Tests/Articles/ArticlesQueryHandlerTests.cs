using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Articles;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Informations;
using NSubstitute;

namespace Fargo.Application.Tests.Articles;

public class ArticlesQueryHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IArticleQueryRepository repository = Substitute.For<IArticleQueryRepository>();
    private readonly TestCurrentActor currentActor = new();

    [Fact]
    public async Task HandleAsync_ShouldForwardTheExternalIdToTheRepository()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: [ActionType.ReadArticle]);

        repository.GetManyInfoOrderedByGuidAsync(
                Arg.Any<Pagination>(),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<Sort?>(),
                Arg.Any<string?>(),
                Arg.Any<ExternalId?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<ArticleDto>([], 0, 1, 10)));

        var externalId = new ExternalId("1234567890128");

        var handler = new ArticlesQueryHandler(ActorTestFactory.Resolver(userRepository), repository, currentActor);

        await handler.HandleAsync(new ArticlesQuery(new Pagination(), ExternalId: externalId));

        await repository.Received(1).GetManyInfoOrderedByGuidAsync(
            Arg.Any<Pagination>(),
            Arg.Any<IReadOnlyCollection<Guid>?>(),
            Arg.Any<Sort?>(),
            Arg.Any<string?>(),
            externalId,
            Arg.Any<CancellationToken>());
    }
}
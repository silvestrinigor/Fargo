using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Articles;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Events;
using NSubstitute;

namespace Fargo.Application.Tests.Articles;

public class ArticleEventsQueryHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IArticleEventQueryRepository repository = Substitute.For<IArticleEventQueryRepository>();
    private readonly TestCurrentActor currentActor = new();

    private ArticleEventsQueryHandler CreateHandler()
        => new(ActorTestFactory.Resolver(userRepository), repository, currentActor);

    [Fact]
    public async Task HandleAsync_WhenPermissionMissing_ShouldThrowAndNotQuery()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: [ActionType.ReadArticleItemEvents]);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ArticleEventsQuery(new Pagination())));

        await repository.DidNotReceiveWithAnyArgs().GetManyInfoAsync(default!);
    }

    [Fact]
    public async Task HandleAsync_WhenPermitted_ShouldScopeToTheActorPartitionsAndForwardTheFilters()
    {
        var partition = Guid.NewGuid();
        ActorTestFactory.ConfigureUserActor(
            userRepository,
            currentActor.Guid,
            permissions: [ActionType.ReadArticleEvents],
            partitionAccesses: [partition]);

        var articleGuid = Guid.NewGuid();
        var actorGuid = Guid.NewGuid();
        var sort = new Sort("occurredat", SortDirection.Descending);

        repository.GetManyInfoAsync(
                Arg.Any<Pagination>(),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<Guid?>(),
                Arg.Any<ArticleEventType?>(),
                Arg.Any<Guid?>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<Sort?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<ArticleEventDto>([], 0, 1, 10)));

        await CreateHandler().HandleAsync(new ArticleEventsQuery(
            new Pagination(),
            ArticleGuid: articleGuid,
            EventType: ArticleEventType.Edited,
            ActorGuid: actorGuid,
            Sort: sort));

        await repository.Received(1).GetManyInfoAsync(
            Arg.Any<Pagination>(),
            Arg.Is<IReadOnlyCollection<Guid>?>(p => p != null && p.Contains(partition)),
            articleGuid,
            ArticleEventType.Edited,
            actorGuid,
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<DateTimeOffset?>(),
            sort,
            Arg.Any<CancellationToken>());
    }
}

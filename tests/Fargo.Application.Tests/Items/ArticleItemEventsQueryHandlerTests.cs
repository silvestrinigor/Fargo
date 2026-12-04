using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Items;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Events;
using NSubstitute;

namespace Fargo.Application.Tests.Items;

public class ArticleItemEventsQueryHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IArticleItemEventQueryRepository itemEventQueryRepository = Substitute.For<IArticleItemEventQueryRepository>();
    private readonly TestCurrentActor currentActor = new();

    private ArticleItemEventsQueryHandler CreateHandler()
        => new(
            ActorTestFactory.Resolver(userRepository),
            itemEventQueryRepository,
            currentActor);

    private static PagedResult<ArticleItemEventDto> EmptyPage()
        => new([], 0, Page.FirstPage.Value, Limit.MaxLimit.Value);

    [Fact]
    public async Task HandleAsync_WhenPermissionDenied_ShouldThrowAndNotQuery()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        var query = new ArticleItemEventsQuery(new Pagination());

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(query));

        await itemEventQueryRepository.DidNotReceive().GetManyInfoAsync(
            Arg.Any<Pagination>(),
            Arg.Any<IReadOnlyCollection<Guid>?>(),
            Arg.Any<Guid?>(),
            Arg.Any<ArticleItemEventType?>(),
            Arg.Any<Guid?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Sort?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenPermitted_ShouldForwardFiltersAndActorPartitionScope()
    {
        var partition = Guid.NewGuid();
        ActorTestFactory.ConfigureUserActor(
            userRepository,
            currentActor.Guid,
            permissions: [ActionType.ReadArticleItemEvents],
            partitionAccesses: [partition]);

        var articleGuid = Guid.NewGuid();
        var periodStart = DateTimeOffset.UtcNow.AddDays(-7);
        var periodEnd = DateTimeOffset.UtcNow;
        var pagination = new Pagination(new Page(2), new Limit(10));

        itemEventQueryRepository.GetManyInfoAsync(
                Arg.Any<Pagination>(),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<Guid?>(),
                Arg.Any<ArticleItemEventType?>(),
                Arg.Any<Guid?>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<Sort?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(EmptyPage()));

        var query = new ArticleItemEventsQuery(
            pagination,
            ArticleGuid: articleGuid,
            EventType: ArticleItemEventType.Moviment,
            PeriodStart: periodStart,
            PeriodEnd: periodEnd);

        var result = await CreateHandler().HandleAsync(query);

        Assert.NotNull(result);

        await itemEventQueryRepository.Received(1).GetManyInfoAsync(
            pagination,
            Arg.Is<IReadOnlyCollection<Guid>?>(p => p != null && p.Contains(partition)),
            articleGuid,
            ArticleItemEventType.Moviment,
            Arg.Any<Guid?>(),
            periodStart,
            periodEnd,
            Arg.Any<Sort?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenActorNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureMissingActor(userRepository, currentActor.Guid);

        var query = new ArticleItemEventsQuery(new Pagination());

        await Assert.ThrowsAsync<ActorNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(query));
    }

    [Fact]
    public async Task HandleAsync_WhenSortProvided_ShouldForwardItToRepository()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository,
            currentActor.Guid,
            permissions: [ActionType.ReadArticleItemEvents]);

        var sort = new Sort("occurredat", SortDirection.Descending);

        itemEventQueryRepository.GetManyInfoAsync(
                Arg.Any<Pagination>(),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<Guid?>(),
                Arg.Any<ArticleItemEventType?>(),
                Arg.Any<Guid?>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<Sort?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(EmptyPage()));

        await CreateHandler().HandleAsync(new ArticleItemEventsQuery(new Pagination(), Sort: sort));

        await itemEventQueryRepository.Received(1).GetManyInfoAsync(
            Arg.Any<Pagination>(),
            Arg.Any<IReadOnlyCollection<Guid>?>(),
            Arg.Any<Guid?>(),
            Arg.Any<ArticleItemEventType?>(),
            Arg.Any<Guid?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<DateTimeOffset?>(),
            sort,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenActorFilterProvided_ShouldForwardIt()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository,
            currentActor.Guid,
            permissions: [ActionType.ReadArticleItemEvents]);

        var actorGuid = Guid.NewGuid();

        itemEventQueryRepository.GetManyInfoAsync(
                Arg.Any<Pagination>(),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<Guid?>(),
                Arg.Any<ArticleItemEventType?>(),
                Arg.Any<Guid?>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<Sort?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(EmptyPage()));

        await CreateHandler().HandleAsync(new ArticleItemEventsQuery(new Pagination(), ActorGuid: actorGuid));

        await itemEventQueryRepository.Received(1).GetManyInfoAsync(
            Arg.Any<Pagination>(),
            Arg.Any<IReadOnlyCollection<Guid>?>(),
            Arg.Any<Guid?>(),
            Arg.Any<ArticleItemEventType?>(),
            actorGuid,
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Sort?>(),
            Arg.Any<CancellationToken>());
    }
}
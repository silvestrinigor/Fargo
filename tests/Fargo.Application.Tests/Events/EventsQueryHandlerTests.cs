using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Events;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Events;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Events;
using NSubstitute;

namespace Fargo.Application.Tests.Events;

public class EventsQueryHandlerTests
{
    private static readonly Guid PartitionGuid = Guid.NewGuid();

    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IEventQueryRepository repository = Substitute.For<IEventQueryRepository>();
    private readonly TestCurrentActor currentActor = new();

    private EventsQueryHandler CreateHandler()
        => new(ActorTestFactory.Resolver(userRepository), repository, currentActor);

    [Fact]
    public async Task HandleAsync_ShouldListOnlyTheKindsTheActorMayRead()
    {
        ConfigureActor(ActionType.ReadArticleEvents, ActionType.ReadUserEvents);

        await CreateHandler().HandleAsync(new EventsQuery(new Pagination()));

        await repository.Received(1).GetManyInfoAsync(
            Arg.Is<IReadOnlySet<EventType>>(k => k != null && k.SetEquals(new[] { EventType.Article, EventType.User })),
            Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<Pagination>(),
            Arg.Any<int?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Guid?>(),
            Arg.Any<Guid?>(),
            Arg.Any<Sort?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_ShouldMapItemPermissionToBothContainerAndStock()
    {
        ConfigureActor(ActionType.ReadItemEvents);

        await CreateHandler().HandleAsync(new EventsQuery(new Pagination()));

        await repository.Received(1).GetManyInfoAsync(
            Arg.Is<IReadOnlySet<EventType>>(k => k != null && k.SetEquals(new[] { EventType.Container, EventType.Stock })),
            Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<Pagination>(),
            Arg.Any<int?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Guid?>(),
            Arg.Any<Guid?>(),
            Arg.Any<Sort?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenKindsAreRequested_ShouldNarrowThemAndNeverAddOneTheActorMayNotRead()
    {
        ConfigureActor(ActionType.ReadArticleEvents, ActionType.ReadUserEvents);

        await CreateHandler().HandleAsync(
            new EventsQuery(new Pagination(), Kinds: [EventType.User, EventType.Partition]));

        await repository.Received(1).GetManyInfoAsync(
            Arg.Is<IReadOnlySet<EventType>>(k => k != null && k.SetEquals(new[] { EventType.User })),
            Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<Pagination>(),
            Arg.Any<int?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Guid?>(),
            Arg.Any<Guid?>(),
            Arg.Any<Sort?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenACorrelationIsGiven_ShouldKeepOnlyItemAndStockKinds()
    {
        ConfigureActor(ActionType.ReadArticleEvents, ActionType.ReadItemEvents);

        await CreateHandler().HandleAsync(new EventsQuery(new Pagination(), CorrelationGuid: Guid.NewGuid()));

        await repository.Received(1).GetManyInfoAsync(
            Arg.Is<IReadOnlySet<EventType>>(k => k != null && k.SetEquals(new[] { EventType.Container, EventType.Stock })),
            Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<Pagination>(),
            Arg.Any<int?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Guid?>(),
            Arg.Any<Guid?>(),
            Arg.Any<Sort?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenTheActorCanReadNoRequestedKind_ShouldReturnAnEmptyPageWithoutQuerying()
    {
        ConfigureActor(ActionType.ReadArticleEvents);

        var result = await CreateHandler().HandleAsync(
            new EventsQuery(new Pagination(), Kinds: [EventType.Partition]));

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
        await DidNotQueryAsync();
    }

    [Fact]
    public async Task HandleAsync_WhenTheActorCanReadNothing_ShouldReturnAnEmptyPageWithoutQuerying()
    {
        ConfigureActor();

        var result = await CreateHandler().HandleAsync(new EventsQuery(new Pagination()));

        Assert.Empty(result.Items);
        await DidNotQueryAsync();
    }

    [Fact]
    public async Task HandleAsync_WhenAnEventTypeIsGivenWithoutASingleKind_ShouldThrowAndNotQuery()
    {
        ConfigureActor(ActionType.ReadArticleEvents, ActionType.ReadUserEvents);

        await Assert.ThrowsAsync<EventTypeNeedsSingleKindFargoApplicationException>(
            () => CreateHandler().HandleAsync(new EventsQuery(new Pagination(), EventType: 1)));

        await DidNotQueryAsync();
    }

    [Fact]
    public async Task HandleAsync_WhenAnEventTypeIsGivenWithSeveralKinds_ShouldThrow()
    {
        ConfigureActor(ActionType.ReadArticleEvents, ActionType.ReadUserEvents);

        await Assert.ThrowsAsync<EventTypeNeedsSingleKindFargoApplicationException>(
            () => CreateHandler().HandleAsync(
                new EventsQuery(new Pagination(), Kinds: [EventType.Article, EventType.User], EventType: 1)));
    }

    [Fact]
    public async Task HandleAsync_WhenAnEventTypeIsGivenWithOneKind_ShouldForwardIt()
    {
        ConfigureActor(ActionType.ReadArticleEvents);

        await CreateHandler().HandleAsync(
            new EventsQuery(new Pagination(), Kinds: [EventType.Article], EventType: 3));

        await repository.Received(1).GetManyInfoAsync(
            Arg.Is<IReadOnlySet<EventType>>(k => k != null && k.SetEquals(new[] { EventType.Article })),
            Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<Pagination>(),
            3,
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Guid?>(),
            Arg.Any<Guid?>(),
            Arg.Any<Sort?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_ShouldForwardTheActorsPartitionAccessAndTheOtherFilters()
    {
        var other = Guid.NewGuid();

        ActorTestFactory.ConfigureUserActor(
            userRepository,
            currentActor.Guid,
            permissions: [ActionType.ReadArticleEvents],
            partitionAccesses: [PartitionGuid, other]);
        StubRepository();

        var pagination = new Pagination(new Page(2), new Limit(10));
        var sort = new Sort("occurredat", SortDirection.Descending);
        var entity = Guid.NewGuid();
        var start = DateTimeOffset.UtcNow.AddDays(-1);
        var end = DateTimeOffset.UtcNow;

        await CreateHandler().HandleAsync(new EventsQuery(
            pagination, Kinds: [EventType.Article], PeriodStart: start, PeriodEnd: end, EntityGuid: entity, Sort: sort));

        await repository.Received(1).GetManyInfoAsync(
            Arg.Any<IReadOnlySet<EventType>>(),
            Arg.Is<IReadOnlyCollection<Guid>>(p => p != null && p.Count == 2 && p.Contains(PartitionGuid) && p.Contains(other)),
            pagination,
            Arg.Any<int?>(),
            start,
            end,
            entity,
            Arg.Any<Guid?>(),
            sort,
            Arg.Any<CancellationToken>());
    }

    private void ConfigureActor(params ActionType[] permissions)
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, permissions: permissions, partitionAccesses: [PartitionGuid]);

        StubRepository();
    }

    private void StubRepository()
        => repository.GetManyInfoAsync(
                Arg.Any<IReadOnlySet<EventType>>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<Pagination>(),
                Arg.Any<int?>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<Sort?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<EventSummaryDto>([], 0, 1, 10)));

    private Task DidNotQueryAsync()
        => repository.DidNotReceiveWithAnyArgs().GetManyInfoAsync(
            default!, default!, default!, default, default, default, default, default, default, default);
}

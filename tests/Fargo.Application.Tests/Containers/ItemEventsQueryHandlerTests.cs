using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Containers;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Containers;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Events;
using NSubstitute;

namespace Fargo.Application.Tests.Containers;

public class ItemEventsQueryHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IItemEventQueryRepository repository = Substitute.For<IItemEventQueryRepository>();
    private readonly TestCurrentActor currentActor = new();

    private ItemEventsQueryHandler Handler()
        => new(ActorTestFactory.Resolver(userRepository), repository, currentActor);

    [Fact]
    public async Task WithoutReadItemEvents_ShouldThrowAndNotQuery()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: [ActionType.ReadArticleItemEvents]);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => Handler().HandleAsync(new ItemEventsQuery(new Pagination())));

        await repository.DidNotReceiveWithAnyArgs().GetManyInfoAsync(default!);
    }

    [Fact]
    public async Task ShouldQueryWithTheFiltersAndThePartitionsOfTheActor()
    {
        var partition = Guid.NewGuid();
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, [ActionType.ReadItemEvents], [partition]);
        var container = Guid.NewGuid();
        var actor = Guid.NewGuid();
        var from = DateTimeOffset.UtcNow.AddDays(-1);
        var to = DateTimeOffset.UtcNow;
        var expected = new PagedResult<ItemEventDto>([], 0, 1, 10);
        repository.GetManyInfoAsync(
                Arg.Any<Pagination>(),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                container,
                ItemEventType.CapacityChanged,
                actor,
                from,
                to,
                Arg.Any<Sort?>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(expected));

        var result = await Handler().HandleAsync(new ItemEventsQuery(
            new Pagination(), container, ItemEventType.CapacityChanged, actor, from, to));

        Assert.Same(expected, result);
        await repository.Received(1).GetManyInfoAsync(
            Arg.Any<Pagination>(),
            Arg.Is<IReadOnlyCollection<Guid>?>(p => p!.Contains(partition)),
            container,
            ItemEventType.CapacityChanged,
            actor,
            from,
            to,
            Arg.Any<Sort?>(),
            Arg.Any<Guid?>(),
            Arg.Any<Guid?>(),
            Arg.Any<CancellationToken>());
    }
}

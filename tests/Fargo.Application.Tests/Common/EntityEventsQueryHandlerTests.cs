using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Partitions;
using Fargo.Application.Queries.ServiceAccounts;
using Fargo.Application.Queries.UserGroups;
using Fargo.Application.Queries.Users;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using NSubstitute;

namespace Fargo.Application.Tests.Common;

public class EntityEventsQueryHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly TestCurrentActor currentActor = new();

    private ActorResolver Resolver() => ActorTestFactory.Resolver(userRepository);

    private void Actor(ActionType permission)
        => ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: [permission]);

    [Fact]
    public async Task UserEvents_WithoutReadUserEvents_ShouldThrowAndNotQuery()
    {
        Actor(ActionType.ReadUser);
        var repository = Substitute.For<IUserEventQueryRepository>();

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => new UserEventsQueryHandler(Resolver(), repository, currentActor)
                .HandleAsync(new UserEventsQuery(new Pagination())));

        await repository.DidNotReceiveWithAnyArgs().GetManyInfoAsync(default!);
    }

    [Fact]
    public async Task UserGroupEvents_WithoutReadUserGroupEvents_ShouldThrowAndNotQuery()
    {
        Actor(ActionType.ReadUserGroup);
        var repository = Substitute.For<IUserGroupEventQueryRepository>();

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => new UserGroupEventsQueryHandler(Resolver(), repository, currentActor)
                .HandleAsync(new UserGroupEventsQuery(new Pagination())));

        await repository.DidNotReceiveWithAnyArgs().GetManyInfoAsync(default!);
    }

    [Fact]
    public async Task ServiceAccountEvents_WithoutReadServiceAccountEvents_ShouldThrowAndNotQuery()
    {
        Actor(ActionType.ReadUserEvents);
        var repository = Substitute.For<IServiceAccountEventQueryRepository>();

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => new ServiceAccountEventsQueryHandler(Resolver(), repository, currentActor)
                .HandleAsync(new ServiceAccountEventsQuery(new Pagination())));

        await repository.DidNotReceiveWithAnyArgs().GetManyInfoAsync(default!);
    }

    [Fact]
    public async Task PartitionEvents_WithoutReadPartitionEvents_ShouldThrowAndNotQuery()
    {
        Actor(ActionType.ReadPartition);
        var repository = Substitute.For<IPartitionEventQueryRepository>();

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => new PartitionEventsQueryHandler(Resolver(), repository, currentActor)
                .HandleAsync(new PartitionEventsQuery(new Pagination())));

        await repository.DidNotReceiveWithAnyArgs().GetManyInfoAsync(default!);
    }
}
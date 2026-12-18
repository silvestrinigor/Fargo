using Fargo.Application.Common.Actors;
using Fargo.Application.Queries.Identity;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using NSubstitute;

namespace Fargo.Application.Tests.Identity;

public class IdentityAccessQueryHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly TestCurrentActor currentActor = new();

    private IdentityAccessQueryHandler CreateHandler()
        => new(ActorTestFactory.Resolver(userRepository), currentActor);

    [Fact]
    public async Task ShouldReturnThePermissionsAndPartitionsOfTheCurrentActor()
    {
        var partitionA = Guid.NewGuid();
        var partitionB = Guid.NewGuid();

        ActorTestFactory.ConfigureUserActor(
            userRepository,
            currentActor.Guid,
            [ActionType.ReadArticle, ActionType.CreateArticle],
            [partitionA, partitionB]);

        var access = await CreateHandler().HandleAsync(new IdentityAccessQuery());

        Assert.Equal(currentActor.Guid, access.Guid);
        Assert.Equal(ActorType.User, access.ActorType);
        Assert.Equal([ActionType.CreateArticle, ActionType.ReadArticle], access.Permissions);
        Assert.Equal(new[] { partitionA, partitionB }.Order(), access.Partitions);
    }

    [Fact]
    public async Task WithoutAnyPermission_ShouldReturnAnEmptyPermissionList()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, []);

        var access = await CreateHandler().HandleAsync(new IdentityAccessQuery());

        Assert.Empty(access.Permissions);
    }

    [Fact]
    public async Task WhenTheActorDoesNotExist_ShouldThrow()
    {
        ActorTestFactory.ConfigureMissingActor(userRepository, currentActor.Guid);

        await Assert.ThrowsAsync<ActorNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new IdentityAccessQuery()));
    }
}

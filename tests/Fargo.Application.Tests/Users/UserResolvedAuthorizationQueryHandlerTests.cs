using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Users;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Users;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using NSubstitute;

namespace Fargo.Application.Tests.Users;

public class UserResolvedAuthorizationQueryHandlerTests
{
    private readonly IUserRepository actorUserRepository = Substitute.For<IUserRepository>();
    private readonly IUserQueryRepository userRepository = Substitute.For<IUserQueryRepository>();
    private readonly IUserResolvedAuthorizationQueryRepository authorizationRepository = Substitute.For<IUserResolvedAuthorizationQueryRepository>();
    private readonly TestCurrentActor currentActor = new();

    private UserResolvedAuthorizationQueryHandler CreateHandler()
        => new(ActorTestFactory.Resolver(actorUserRepository), userRepository, authorizationRepository, currentActor);

    [Fact]
    public async Task SelfInspection_ShouldNotRequireReadUser()
    {
        var partitions = new[] { Guid.NewGuid() };
        ActorTestFactory.ConfigureUserActor(actorUserRepository, currentActor.Guid, [], partitions);
        userRepository.GetInfoByGuidAsync(currentActor.Guid, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new UserDto(
                currentActor.Guid,
                new Fargo.Core.Informations.Nameid("self"),
                null,
                null,
                Fargo.Core.Informations.Description.Empty,
                true,
                false,
                new UserAuthenticationDto(),
                [], [], [], []));
        authorizationRepository.GetAsync(currentActor.Guid, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new UserResolvedAuthorizationDto(currentActor.Guid, true, [], []));

        var result = await CreateHandler().HandleAsync(new UserResolvedAuthorizationQuery(currentActor.Guid));

        Assert.NotNull(result);
    }

    [Fact]
    public async Task AnotherUser_WithoutReadUser_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(actorUserRepository, currentActor.Guid, []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new UserResolvedAuthorizationQuery(Guid.NewGuid())));
    }

    [Fact]
    public async Task InvisibleTarget_ShouldReturnNullWithoutLoadingAuthorization()
    {
        ActorTestFactory.ConfigureUserActor(actorUserRepository, currentActor.Guid, [ActionType.ReadUser]);
        var target = Guid.NewGuid();
        userRepository.GetInfoByGuidAsync(target, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns((UserDto?)null);

        var result = await CreateHandler().HandleAsync(new UserResolvedAuthorizationQuery(target));

        Assert.Null(result);
        await authorizationRepository.DidNotReceiveWithAnyArgs().GetAsync(default, default!, default);
    }
}

using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Identity;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Identity;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Informations;
using NSubstitute;

namespace Fargo.Application.Tests.Identity;

public class IdentityMeQueryHandlerTests
{
    private readonly IUserQueryRepository userRepository = Substitute.For<IUserQueryRepository>();
    private readonly TestCurrentActor currentActor = new();

    private IdentityMeQueryHandler CreateHandler() => new(userRepository, currentActor);

    [Fact]
    public async Task ShouldReturnTheIdentityOfTheCurrentUser()
    {
        var expected = new IdentityMeDto(
            currentActor.Guid, new Nameid("tester"), null, null, Description.Empty, false, null);

        userRepository.GetIdentityAsync(currentActor.Guid, Arg.Any<CancellationToken>()).Returns(expected);

        var me = await CreateHandler().HandleAsync(new IdentityMeQuery());

        Assert.Equal(expected, me);
    }

    [Fact]
    public async Task WhenTheCurrentActorIsNotAUser_ShouldThrow()
    {
        userRepository.GetIdentityAsync(currentActor.Guid, Arg.Any<CancellationToken>()).Returns((IdentityMeDto?)null);

        await Assert.ThrowsAsync<ActorNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new IdentityMeQuery()));
    }
}

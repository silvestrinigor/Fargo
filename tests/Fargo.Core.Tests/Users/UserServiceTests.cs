using Fargo.Core.Common;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Exceptions.Actors;
using Fargo.Core.Informations;
using NSubstitute;

namespace Fargo.Core.Tests.Users;

public class UserServiceTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();

    [Fact]
    public async Task ValidateUserNameidIsAvailableAsync_WhenNameidIsFree_ShouldNotThrow()
    {
        userRepository.ExistsByNameidAsync(Arg.Any<Nameid>(), Arg.Any<CancellationToken>()).Returns(false);

        await new UserService(userRepository).ValidateUserNameidIsAvailableAsync(new Nameid("alice"));
    }

    [Fact]
    public async Task ValidateUserNameidIsAvailableAsync_WhenNameidIsTaken_ShouldThrowWithItsCode()
    {
        userRepository.ExistsByNameidAsync(Arg.Any<Nameid>(), Arg.Any<CancellationToken>()).Returns(true);

        var ex = await Assert.ThrowsAsync<UserNameidInUseFargoCoreException>(
            () => new UserService(userRepository).ValidateUserNameidIsAvailableAsync(new Nameid("alice")));

        Assert.Equal(FargoErrorCodes.UserNameidInUse, ex.Code);
        Assert.Equal(FargoErrorType.Conflict, ex.ErrorType);
        Assert.Equal(new Nameid("alice"), ex.Nameid);
    }
}

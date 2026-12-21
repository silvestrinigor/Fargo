using Fargo.Core.Common;
using Fargo.Core.Entities.UserGroups;
using NSubstitute;

using Fargo.Core.Informations;

namespace Fargo.Core.Tests.UserGroups;

public class UserGroupServiceTests
{
    private readonly IUserGroupRepository userGroupRepository;
    private readonly UserGroupService userGroupService;

    public UserGroupServiceTests()
    {
        userGroupRepository = Substitute.For<IUserGroupRepository>();
        userGroupService = new UserGroupService(userGroupRepository);
    }

    [Fact]
    public async Task ValidateParentUserGroupAssignmentHierarchyAsync_WhenUserGroupIsValid_ShouldNotThrowException()
    {
        var userGroup1 = UserGroup.CreateUserGroup(new Nameid("test.group"));
        var userGroup2 = UserGroup.CreateUserGroup(new Nameid("test.group"));
        userGroupRepository
        .GetDescendantUserGroupGuidsAsync(userGroup2.Guid, includeRoot: false, Arg.Any<CancellationToken>())
        .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([]));

        await userGroupService.ValidateParentUserGroupAssignmentHierarchyAsync(userGroup1, userGroup2);
    }

    [Fact]
    public async Task ValidateParentUserGroupAssignmentHierarchyAsync_WhenCreatesCircularHierarchy_ShouldThrowException()
    {
        var userGroup1 = UserGroup.CreateUserGroup(new Nameid("test.group"));
        var userGroup2 = UserGroup.CreateUserGroup(new Nameid("test.group"));
        var userGroup3 = UserGroup.CreateUserGroup(new Nameid("test.group"));
        userGroup2.SetParentUserGroup(userGroup1);

        userGroup3.SetParentUserGroup(userGroup2);
        userGroupRepository
        .GetDescendantUserGroupGuidsAsync(userGroup1.Guid, includeRoot: false, Arg.Any<CancellationToken>())
        .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([userGroup2.Guid, userGroup3.Guid]));

        async Task function() => await userGroupService.ValidateParentUserGroupAssignmentHierarchyAsync(userGroup3, userGroup1);

        var ex = await Assert.ThrowsAnyAsync<FargoCoreException>(function);
        Assert.Equal(FargoErrorType.InvalidOperation, ex.ErrorType);
        Assert.Equal(FargoErrorCodes.UserGroupCircularHierarchy, ex.Code);
    }
}

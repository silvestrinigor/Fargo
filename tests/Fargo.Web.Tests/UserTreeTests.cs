using System.Globalization;
using Fargo.Web.Users;

namespace Fargo.Web.Tests;

public class UserTreeTests
{
    private static readonly Guid Admins = Guid.NewGuid();
    private static readonly Guid Operators = Guid.NewGuid();
    private static readonly Guid Night = Guid.NewGuid();
    private static readonly Guid Hidden = Guid.NewGuid();
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Bob = Guid.NewGuid();
    private static readonly Guid Carl = Guid.NewGuid();

    public UserTreeTests() => CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en");

    private static UserGroupListItem G(Guid guid, string nameid, Guid? parent = null, string? description = null)
        => new(guid, nameid, description, true, false, parent);

    private static UserListItem U(Guid guid, string nameid, params Guid[] groups)
        => new(guid, nameid, null, null, true, false, groups);

    private static UserTree Tree() => new(
        [G(Operators, "operators"), G(Night, "night-shift", Operators, "Works at night"), G(Admins, "administrators")],
        [U(Bob, "bob", Night, Admins), U(Ana, "ana", Operators), U(Carl, "carl", Hidden)]);

    [Fact]
    public void ShouldNestGroupsAndPutEachUserUnderItsGroups()
    {
        var tree = Tree();

        Assert.Equal(["administrators", "operators"], tree.Groups.Roots.Select(g => g.Nameid));
        Assert.Equal(["night-shift"], tree.Groups.ChildrenOf(Operators).Select(g => g.Nameid));
        Assert.Equal(["ana"], tree.MembersOf(Operators).Select(u => u.Nameid));
        Assert.Equal(["bob"], tree.MembersOf(Night).Select(u => u.Nameid));
        Assert.Equal(["bob"], tree.MembersOf(Admins).Select(u => u.Nameid));
    }

    [Fact]
    public void AUserInNoVisibleGroup_ShouldBeUngrouped()
        => Assert.Equal([Carl], Tree().Ungrouped.Select(u => u.Guid));

    [Fact]
    public void AGroupWhoseParentIsNotVisible_ShouldBeARoot()
    {
        var tree = new UserTree([G(Night, "night-shift", Operators)], []);

        Assert.Equal([Night], tree.Groups.Roots.Select(g => g.Guid));
    }

    [Fact]
    public void ACycle_ShouldNotLoopAndShouldKeepEveryGroup()
    {
        var tree = new UserTree([G(Operators, "operators", Night), G(Night, "night-shift", Operators)], []);

        Assert.Equal(2, tree.Groups.InTreeOrder().Count());
    }

    [Fact]
    public void ASearchForAUser_ShouldOpenThePathToEachOfItsGroups()
    {
        var filter = Tree().Filter("bob");

        Assert.True(filter.IsSearch);
        Assert.Equal(1, filter.Matches);
        Assert.Equal([Bob], filter.VisibleUsers);
        Assert.Equal(new HashSet<Guid> { Night, Operators, Admins }, filter.VisibleGroups.ToHashSet());
        Assert.Contains(Operators, filter.Open);
        Assert.Contains(Night, filter.Open);
    }

    [Fact]
    public void ASearchForAGroup_ShouldShowItsMembersAndItsDescriptionShouldMatch()
    {
        var filter = Tree().Filter("at night");

        Assert.Equal(new HashSet<Guid> { Night, Operators }, filter.VisibleGroups.ToHashSet());
        Assert.Contains(Bob, filter.VisibleUsers);
        Assert.DoesNotContain(Ana, filter.VisibleUsers);
    }

    [Fact]
    public void WithoutASearch_EverythingShouldBeVisible()
    {
        var filter = Tree().Filter("  ");

        Assert.False(filter.IsSearch);
        Assert.Equal(3, filter.VisibleGroups.Count);
        Assert.Equal(3, filter.VisibleUsers.Count);
    }

    [Fact]
    public void DescendantsOf_ShouldListEveryGroupBelow()
        => Assert.Equal([Night], Tree().Groups.DescendantsOf(Operators));
}

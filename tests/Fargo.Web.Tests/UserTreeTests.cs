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
    public void ShouldNestGroupsAndPutEachUserUnderItsVisibleGroups()
    {
        var tree = Tree();

        Assert.Equal(["administrators", "operators"], tree.Groups.Roots.Select(g => g.Nameid));
        Assert.Equal(["night-shift"], tree.Groups.ChildrenOf(Operators).Select(g => g.Nameid));
        Assert.Equal(["ana"], tree.MembersOf(Operators).Select(u => u.Nameid));
        Assert.Equal(["bob"], tree.MembersOf(Night).Select(u => u.Nameid));
        Assert.Equal(["bob"], tree.MembersOf(Admins).Select(u => u.Nameid));
    }

    [Fact]
    public void AUserWithNoMemberships_ShouldBeUngrouped()
    {
        var tree = new UserTree([G(Operators, "operators")], [U(Ana, "ana"), U(Bob, "bob", Operators)]);

        Assert.Equal([Ana], tree.Ungrouped.Select(u => u.Guid));
    }

    [Fact]
    public void AUserWhoseGroupsAreAllHidden_ShouldGoUnderAPlaceholderNotUngrouped()
    {
        // Carl is only in the Hidden group, which is not in the loaded set.
        var tree = Tree();

        Assert.DoesNotContain(Carl, tree.Ungrouped.Select(u => u.Guid));
        Assert.Equal([Hidden], tree.RestrictedGroups.Select(g => g.Guid));
        Assert.Equal([Carl], tree.RestrictedGroups.Single().Users.Select(u => u.Guid));
    }

    [Fact]
    public void UsersInDifferentHiddenGroups_ShouldGetSeparatePlaceholders()
    {
        var other = Guid.NewGuid();
        var tree = new UserTree([], [U(Ana, "ana", Hidden), U(Bob, "bob", other)]);

        Assert.Equal(2, tree.RestrictedGroups.Count);
        Assert.Equal([Ana], tree.RestrictedGroups.Single(g => g.Guid == Hidden).Users.Select(u => u.Guid));
        Assert.Equal([Bob], tree.RestrictedGroups.Single(g => g.Guid == other).Users.Select(u => u.Guid));
    }

    [Fact]
    public void UsersInTheSameHiddenGroup_ShouldShareOnePlaceholder()
    {
        var tree = new UserTree([], [U(Ana, "ana", Hidden), U(Bob, "bob", Hidden)]);

        var placeholder = Assert.Single(tree.RestrictedGroups);
        Assert.Equal([Ana, Bob], placeholder.Users.Select(u => u.Guid));
    }

    [Fact]
    public void AUserInAVisibleAndAHiddenGroup_ShouldAppearUnderBothAndBeFlaggedHidden()
    {
        var tree = new UserTree([G(Operators, "operators")], [U(Ana, "ana", Operators, Hidden)]);

        Assert.Equal([Ana], tree.MembersOf(Operators).Select(u => u.Guid));
        Assert.Equal([Ana], tree.RestrictedGroups.Single(g => g.Guid == Hidden).Users.Select(u => u.Guid));
        Assert.True(tree.HasHiddenMembership(tree.FindUser(Ana)!));
    }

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

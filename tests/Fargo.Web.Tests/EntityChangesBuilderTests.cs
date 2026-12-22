using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Fargo.Web.Items;
using Fargo.Web.ServiceAccounts;
using Fargo.Web.Users;

namespace Fargo.Web.Tests;

public class EntityChangesBuilderTests
{
    private static readonly Guid GroupA = Guid.NewGuid();
    private static readonly Guid GroupB = Guid.NewGuid();
    private static readonly Guid PartitionA = Guid.NewGuid();
    private static readonly Guid PartitionB = Guid.NewGuid();

    private static UserEditModel User() => new()
    {
        Nameid = "ana",
        FirstName = "Ana",
        Description = "Operator",
        Groups = [new NamedReference(GroupA, "operators")],
        Access = new ActorAccessModel
        {
            Permissions = [FargoPermissions.ReadItem],
            Partitions = [new NamedReference(PartitionA, "A")]
        },
        OriginalFirstName = "Ana"
    };

    [Fact]
    public void AUserWithoutChanges_ShouldSendNothingInAnyTopic()
    {
        foreach (var topic in UserTabs.Editable)
        {
            Assert.False(UserChangesBuilder.Build(User(), User(), topic).HasChanges);
        }
    }

    [Fact]
    public void UserGeneral_ShouldSendOnlyTheChangedTrimmedFields()
    {
        var edited = User();
        edited.LastName = "  Silva ";

        var changes = UserChangesBuilder.Build(User(), edited, UserTabs.General);

        Assert.Equal("Silva", changes.Fields?.LastName);
        Assert.Null(changes.Fields?.Nameid);
        Assert.Null(changes.Fields?.FirstName);
    }

    [Fact]
    public void ASaveCoversTheOpenTopicOnly()
    {
        var edited = User();
        edited.Nameid = "ana.silva";
        edited.Groups.Add(new NamedReference(GroupB, "night"));

        var changes = UserChangesBuilder.Build(User(), edited, UserTabs.Groups);

        Assert.Null(changes.Fields);
        Assert.Equal([GroupB], changes.Groups?.UserGroupsToAdd?.Select(g => g!.Value));
        Assert.Empty(changes.Groups?.UserGroupsToRemove ?? []);
    }

    [Fact]
    public void Permissions_ShouldSendWhatWasAddedAndRemoved()
    {
        var edited = User();
        edited.Access.Permissions.Remove(FargoPermissions.ReadItem);
        edited.Access.Permissions.Add(FargoPermissions.MoveItem);

        var changes = UserChangesBuilder.Build(User(), edited, UserTabs.Permissions);

        Assert.Equal([FargoPermissions.MoveItem], changes.Permissions?.PermissionsToGrant?.Select(p => p!.Value));
        Assert.Equal([FargoPermissions.ReadItem], changes.Permissions?.PermissionsToRemove?.Select(p => p!.Value));
    }

    [Fact]
    public void Partitions_ShouldSendBothListsInOneRequest()
    {
        var edited = User();
        edited.Access.Partitions.Clear();
        edited.Access.PartitionAccesses.Add(new NamedReference(PartitionB, "B"));

        var changes = UserChangesBuilder.Build(User(), edited, UserTabs.Partitions);

        Assert.Equal([PartitionA], changes.Partitions?.PartitionsToRemove?.Select(p => p!.Value));
        Assert.Equal([PartitionB], changes.Partitions?.PartitionAccessesToSet?.Select(p => p.PartitionGuid!.Value));
    }

    [Fact]
    public void PermissionStates_ShouldSendGrantDenyAndClear()
    {
        var original = User();
        original.PermissionStates[FargoPermissions.ReadItem] = AuthorizationStateView.Granted;
        original.PermissionStates[FargoPermissions.MoveItem] = AuthorizationStateView.Denied;
        var edited = original.Copy();
        edited.PermissionStates[FargoPermissions.ReadItem] = AuthorizationStateView.Denied;
        edited.PermissionStates[FargoPermissions.MoveItem] = AuthorizationStateView.Undefined;
        edited.PermissionStates[FargoPermissions.CreateItem] = AuthorizationStateView.Granted;

        var change = UserChangesBuilder.Build(original, edited, UserTabs.Permissions).Permissions;

        Assert.Equal([FargoPermissions.CreateItem], change?.PermissionsToGrant?.Select(x => x!.Value));
        Assert.Equal([FargoPermissions.ReadItem], change?.PermissionsToDeny?.Select(x => x!.Value));
        Assert.Equal([FargoPermissions.MoveItem], change?.PermissionsToRemove?.Select(x => x!.Value));
    }

    [Fact]
    public void PartitionAccessStates_ShouldSendGrantsAndClearedAsRemoval()
    {
        var original = User();
        original.PartitionAccessStates[PartitionA] = new(
            new NamedReference(PartitionA, "A"), AuthorizationStateView.Granted, 2);
        var edited = original.Copy();
        edited.PartitionAccessStates[PartitionA] = new(
            new NamedReference(PartitionA, "A"), AuthorizationStateView.Undefined, 2);
        edited.PartitionAccessStates[PartitionB] = new(
            new NamedReference(PartitionB, "B"), AuthorizationStateView.Granted, 1);

        var partitions = UserChangesBuilder.Build(original, edited, UserTabs.Partitions).Partitions;

        Assert.Contains(partitions?.PartitionAccessesToSet!, x => x.PartitionGuid == PartitionB && x.AccessType == 1);
        Assert.Contains(partitions?.PartitionAccessesToRemove!, x => x == PartitionA);
    }

    [Fact]
    public void AFirstNameOnceSet_CannotBeCleared()
    {
        var edited = User();
        edited.FirstName = " ";

        var results = edited.Validate(new System.ComponentModel.DataAnnotations.ValidationContext(edited)).ToList();

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(UserEditModel.FirstName)));
    }

    [Fact]
    public void ServiceAccountPermissionStates_ShouldSendGrantDenyAndClear()
    {
        var original = new ServiceAccountEditModel();
        original.PermissionStates[FargoPermissions.ReadItem] = AuthorizationStateView.Granted;
        original.PermissionStates[FargoPermissions.MoveItem] = AuthorizationStateView.Denied;
        var edited = original.Copy();
        edited.PermissionStates[FargoPermissions.ReadItem] = AuthorizationStateView.Denied;
        edited.PermissionStates[FargoPermissions.MoveItem] = AuthorizationStateView.Undefined;

        var change = ServiceAccountChangesBuilder.Build(
            original, edited, ServiceAccountTabs.Permissions).Permissions;

        Assert.Equal([FargoPermissions.ReadItem], change?.PermissionsToDeny?.Select(x => x!.Value));
        Assert.Equal([FargoPermissions.MoveItem], change?.PermissionsToRemove?.Select(x => x!.Value));
    }

    [Fact]
    public void UserGroupPermissionStates_ShouldSendDenyAndClear()
    {
        var original = new UserGroupEditModel { Nameid = "night" };
        original.PermissionStates[FargoPermissions.ReadItem] = AuthorizationStateView.Granted;
        var edited = original.Copy();
        edited.PermissionStates[FargoPermissions.ReadItem] = AuthorizationStateView.Denied;
        edited.PermissionStates[FargoPermissions.MoveItem] = AuthorizationStateView.Granted;

        var change = UserGroupChangesBuilder.Build(original, edited, UserGroupTabs.Permissions).Permissions;

        Assert.Equal([FargoPermissions.MoveItem], change?.PermissionsToGrant?.Select(x => x!.Value));
        Assert.Equal([FargoPermissions.ReadItem], change?.PermissionsToDeny?.Select(x => x!.Value));
    }

    [Fact]
    public void AGroupMovedToTheTop_ShouldRemoveItsParent()
    {
        var original = new UserGroupEditModel { Nameid = "night", ParentGuid = GroupA };
        var edited = original.Copy();
        edited.ParentGuid = null;

        var changes = UserGroupChangesBuilder.Build(original, edited, UserGroupTabs.Hierarchy);

        Assert.True(changes.RemoveParent);
        Assert.Null(changes.NewParentGuid);
    }

    [Fact]
    public void AGroupMovedUnderAnother_ShouldSetTheNewParent()
    {
        var original = new UserGroupEditModel { Nameid = "night" };
        var edited = original.Copy();
        edited.ParentGuid = GroupB;

        var changes = UserGroupChangesBuilder.Build(original, edited, UserGroupTabs.Hierarchy);

        Assert.Equal(GroupB, changes.NewParentGuid);
        Assert.False(changes.RemoveParent);
    }

    [Fact]
    public void AClearedServiceAccountDescription_ShouldBeSentAsEmptyText()
    {
        var original = new ServiceAccountEditModel { Description = "ERP" };
        var edited = original.Copy();
        edited.Description = "";

        var changes = ServiceAccountChangesBuilder.Build(original, edited, ServiceAccountTabs.General);

        Assert.Equal(string.Empty, changes.Fields?.Description);
    }

    [Fact]
    public void ItemPartitions_ShouldSendWhatWasAddedAndRemoved()
    {
        var original = new ItemEditModel { Partitions = [new NamedReference(PartitionA, "A")] };
        var edited = original.Copy();
        edited.Partitions.Clear();
        edited.Partitions.Add(new NamedReference(PartitionB, "B"));

        var (add, remove) = ItemEditModel.Changes(original, edited);

        Assert.Equal([PartitionB], add);
        Assert.Equal([PartitionA], remove);
        Assert.False(ItemEditModel.HasChanges(original, original.Copy()));
    }

    [Theory]
    [InlineData("ana", true)]
    [InlineData("ana.silva-2", true)]
    [InlineData("an", false)]
    [InlineData(".ana", false)]
    [InlineData("ana..silva", false)]
    [InlineData("ana silva", false)]
    [InlineData("ana-", false)]
    public void NameidPattern_ShouldMatchTheApiRules(string nameid, bool valid)
        => Assert.Equal(valid, System.Text.RegularExpressions.Regex.IsMatch(nameid, UserRules.NameidPattern));

    [Fact]
    public void ShortIdentifier_ShouldBeTheFirstEightCharactersInUpperCase()
        => Assert.Equal("1D222C38", Identifiers.Short(Guid.Parse("1d222c38-14b3-4ffb-9097-5b4233409a2e")));

    [Fact]
    public void ThePermissionCatalog_ShouldListEveryPermissionOnce()
    {
        var known = typeof(FargoPermissions).GetFields()
            .Where(f => f.IsLiteral)
            .Select(f => (int)f.GetRawConstantValue()!)
            .Order()
            .ToList();

        var listed = PermissionCatalog.Groups.SelectMany(g => g.Permissions).Select(p => p.Value).ToList();

        Assert.Equal(listed.Count, listed.Distinct().Count());
        Assert.Equal(known, listed.Order().ToList());
    }
}

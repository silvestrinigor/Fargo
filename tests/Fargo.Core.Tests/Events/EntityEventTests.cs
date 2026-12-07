using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Events;
using Fargo.Core.Identity.Credentials;
using Fargo.Core.Informations;

namespace Fargo.Core.Tests.Events;

public class EntityEventTests
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Who = Guid.Parse("7a1c0000-0000-4000-8000-0000000000ac");

    [Fact]
    public void UserEvent_ShouldRecordTheUserTheTypeAndTheActor()
    {
        var user = Actor.NewUser(new Nameid("target")).User!;

        var created = UserEvent.NewCreatedEvent(user.Actor, Instant, Who);
        var reset = UserEvent.NewPasswordResetEvent(user.Actor, Instant, Who);

        Assert.Equal(user.ActorGuid, created.UserGuid);
        Assert.Equal(UserEventType.Created, created.UserEventType);
        Assert.Equal(UserEventType.PasswordReset, reset.UserEventType);
        Assert.Equal(EventType.User, created.EventType);
        Assert.Equal(Who, created.ActorGuid);
        Assert.Equal(Instant, created.OccurredAt);
        Assert.Empty(created.ChangedFields);
    }

    [Fact]
    public void UserGroupEvent_ShouldRecordTheGroupTheTypeAndTheActor()
    {
        var group = UserGroup.CreateUserGroup(new Nameid("editors"));

        var evt = UserGroupEvent.NewParentChangedEvent(group, Instant, Who);

        Assert.Equal(group.Guid, evt.UserGroupGuid);
        Assert.Equal(UserGroupEventType.ParentChanged, evt.UserGroupEventType);
        Assert.Equal(EventType.UserGroup, evt.EventType);
        Assert.Equal(Who, evt.ActorGuid);
    }

    [Fact]
    public void ServiceAccountEvent_ShouldRecordTheAccountTheTypeAndTheActor()
    {
        var account = Actor.NewServiceAccount(new Nameid("robot"), new PasswordHash("hash")).ServiceAccount!;

        var evt = ServiceAccountEvent.NewSecretRotatedEvent(account.Actor, Instant, Who);

        Assert.Equal(account.ActorGuid, evt.ServiceAccountGuid);
        Assert.Equal(ServiceAccountEventType.SecretRotated, evt.ServiceAccountEventType);
        Assert.Equal(EventType.ServiceAccount, evt.EventType);
    }

    [Fact]
    public void PartitionEvent_ShouldRecordThePartitionTheTypeAndTheActor()
    {
        var partition = Partition.CreatePartition(new Name("Child"), Partition.CreateGlobalPartition(new Name("Global")));

        var evt = PartitionEvent.NewCreatedEvent(partition, Instant, Who);

        Assert.Equal(partition.Guid, evt.PartitionGuid);
        Assert.Equal(PartitionEventType.Created, evt.PartitionEventType);
        Assert.Equal(EventType.Partition, evt.EventType);
    }

    [Fact]
    public void NewEditedEvent_ShouldKeepTheChangedFieldsAndRejectAnEmptyList()
    {
        var partition = Partition.CreateGlobalPartition(new Name("Global"));

        var evt = PartitionEvent.NewEditedEvent(partition, ["name", "description"], Instant, Who);

        Assert.Equal(["name", "description"], evt.ChangedFields);
        Assert.Throws<ArgumentException>(() => PartitionEvent.NewEditedEvent(partition, [], Instant, Who));
    }
}

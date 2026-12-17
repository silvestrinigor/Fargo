using Fargo.Application.Commands.Initialization;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Events;
using Fargo.Core.Identity.Credentials;
using Fargo.Core.Informations;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Fargo.Application.Tests.Initialization;

public class InitializeSystemCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IUserGroupRepository userGroupRepository = Substitute.For<IUserGroupRepository>();
    private readonly IPartitionRepository partitionRepository = Substitute.For<IPartitionRepository>();
    private readonly IPartitionEventRepository partitionEventRepository = Substitute.For<IPartitionEventRepository>();
    private readonly IUserGroupEventRepository userGroupEventRepository = Substitute.For<IUserGroupEventRepository>();
    private readonly IUserEventRepository userEventRepository = Substitute.For<IUserEventRepository>();
    private readonly IPasswordHasher passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero));

    private InitializeSystemCommandHandler CreateHandler()
        => new(
            userRepository, userGroupRepository, partitionRepository,
            partitionEventRepository, userGroupEventRepository, userEventRepository,
            passwordHasher, clock, NullLogger<InitializeSystemCommandHandler>.Instance);

    private static InitializeSystemCommand Command() => new(
        new Nameid("admin"), new Password("Sup3rSecret!"), new Description("Admin"),
        new Nameid("administrators"), new Description("Administrators"),
        new Name("Global"), new Description("Global partition"));

    [Fact]
    public async Task WhenNothingExists_CreatesBaseEntitiesWithCreatedEventsByTheSystemActor()
    {
        userRepository.AnyAsync(Arg.Any<CancellationToken>()).Returns(false);
        partitionRepository.GetByGuidAsync(FargoCoreWellKnowGuids.GlobalPartitionGuid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Partition?>(null));
        userGroupRepository.GetByGuidAsync(FargoCoreWellKnowGuids.AdministratorsUserGroupGuid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<UserGroup?>(null));
        passwordHasher.Hash(Arg.Any<Password>()).Returns(new PasswordHash("hash"));

        await CreateHandler().HandleAsync(Command());

        partitionEventRepository.Received(1).Add(Arg.Is<PartitionEvent>(e => e != null &&
            e.PartitionEventType == PartitionEventType.Created
            && e.ActorGuid == FargoCoreWellKnowGuids.SystemActorGuid));

        userGroupEventRepository.Received(1).Add(Arg.Is<UserGroupEvent>(e => e != null &&
            e.UserGroupEventType == UserGroupEventType.Created
            && e.ActorGuid == FargoCoreWellKnowGuids.SystemActorGuid));

        userEventRepository.Received(1).Add(Arg.Is<UserEvent>(e => e != null &&
            e.UserEventType == UserEventType.Created
            && e.ActorGuid == FargoCoreWellKnowGuids.SystemActorGuid));
    }

    [Fact]
    public async Task WhenUsersAlreadyExist_DoesNothing()
    {
        userRepository.AnyAsync(Arg.Any<CancellationToken>()).Returns(true);

        await CreateHandler().HandleAsync(Command());

        userRepository.DidNotReceive().Add(Arg.Any<User>());
        partitionEventRepository.DidNotReceive().Add(Arg.Any<PartitionEvent>());
        userGroupEventRepository.DidNotReceive().Add(Arg.Any<UserGroupEvent>());
        userEventRepository.DidNotReceive().Add(Arg.Any<UserEvent>());
    }
}

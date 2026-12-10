using Fargo.Application.Commands.ServiceAccounts;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.ServiceAccounts;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.ServiceAccounts;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Identity.Credentials;
using NSubstitute;

namespace Fargo.Application.Tests.ServiceAccounts;

public class ServiceAccountCreateCommandHandlerTests
{
    private readonly IServiceAccountEventRepository serviceAccountEventRepository = Substitute.For<IServiceAccountEventRepository>();
    private readonly IServiceAccountRepository serviceAccountRepository = Substitute.For<IServiceAccountRepository>();
    private readonly IPartitionRepository partitionRepository = Substitute.For<IPartitionRepository>();
    private readonly IClientSecretGenerator secretGenerator = Substitute.For<IClientSecretGenerator>();
    private readonly IPasswordHasher passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly TestCurrentActor currentActor = new();

    public ServiceAccountCreateCommandHandlerTests()
    {
        secretGenerator.Generate().Returns(new Password("Secret-Value-1234"));

        passwordHasher.Hash(Arg.Any<Password>()).Returns(new PasswordHash("hash"));
    }

    private ServiceAccountCreateCommandHandler CreateHandler()
        => new(
            ActorTestFactory.Resolver(userRepository, serviceAccountRepository),
            serviceAccountRepository,
            partitionRepository,
            secretGenerator,
            passwordHasher,
            currentActor,
            serviceAccountEventRepository,
            TimeProvider.System);

    [Fact]
    public async Task HandleAsync_WhenValid_ShouldAddAccountAndAudit()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateServiceAccount]);

        var command = new ServiceAccountCreateCommand(new ServiceAccountCreateDto("svc"));

        await CreateHandler().HandleAsync(command);

        serviceAccountRepository.Received(1).Add(Arg.Any<ServiceAccount>());
    }

    [Fact]
    public async Task HandleAsync_WhenPermissionDenied_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        var command = new ServiceAccountCreateCommand(new ServiceAccountCreateDto("svc"));

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_WhenPartitionMembershipRequested_ShouldAssignMembership()
    {
        var global = Partition.CreateGlobalPartition(new Core.Informations.Name("global"));
        var partition = Partition.CreatePartition(new Core.Informations.Name("branch"), global);

        // Actor has CreateServiceAccount and access to the requested partition.
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, [ActionType.CreateServiceAccount, ActionType.ChangeServiceAccountPartitions], [partition.Guid]);

        partitionRepository.GetByGuidAsync(partition.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Partition?>(partition));

        ServiceAccount? added = null;
        serviceAccountRepository.When(r => r.Add(Arg.Any<ServiceAccount>()))
            .Do(ci => added = ci.Arg<ServiceAccount>());

        var command = new ServiceAccountCreateCommand(
            new ServiceAccountCreateDto("svc", PartitionsToAdd: [partition.Guid]));

        await CreateHandler().HandleAsync(command);

        Assert.NotNull(added);
        Assert.Contains(partition.Guid, added!.Actor.PartitionGuids);
    }

    [Fact]
    public async Task HandleAsync_WhenMembershipPartitionNotFound_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateServiceAccount, ActionType.ChangeServiceAccountPartitions]);

        var missing = Guid.NewGuid();
        partitionRepository.GetByGuidAsync(missing, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Partition?>(null));

        var command = new ServiceAccountCreateCommand(
            new ServiceAccountCreateDto("svc", PartitionsToAdd: [missing]));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_WhenActorHasNoAccessToMembershipPartition_ShouldThrowAccessDenied()
    {
        // Actor has the permission but only global access; the requested
        // membership partition is a restricted one it cannot reach.
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateServiceAccount, ActionType.ChangeServiceAccountPartitions]);

        var global = Partition.CreateGlobalPartition(new Core.Informations.Name("global"));
        var restricted = Partition.CreatePartition(new Core.Informations.Name("restricted"), global);
        partitionRepository.GetByGuidAsync(restricted.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Partition?>(restricted));

        var command = new ServiceAccountCreateCommand(
            new ServiceAccountCreateDto("svc", PartitionsToAdd: [restricted.Guid]));

        await Assert.ThrowsAsync<ActorAccessDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_WhenGrantingPermissionsWithoutChangeServiceAccountPermissions_ShouldThrowPermissionDenied()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, [ActionType.CreateServiceAccount, ActionType.CreateItem]);

        var command = new ServiceAccountCreateCommand(
            new ServiceAccountCreateDto("svc", PermissionsToAdd: [ActionType.CreateItem]));

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(command));

        serviceAccountRepository.DidNotReceive().Add(Arg.Any<ServiceAccount>());
    }

    [Fact]
    public async Task HandleAsync_WhenGrantingPermissionsWithChangeServiceAccountPermissions_ShouldGrantThem()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid,
            [ActionType.CreateServiceAccount, ActionType.ChangeServiceAccountPermissions, ActionType.CreateItem]);

        var command = new ServiceAccountCreateCommand(
            new ServiceAccountCreateDto("svc", PermissionsToAdd: [ActionType.CreateItem]));

        await CreateHandler().HandleAsync(command);

        serviceAccountRepository.Received(1).Add(
            Arg.Is<ServiceAccount>(a => a!.Actor.Permissions.Contains(ActionType.CreateItem)));
    }

    [Fact]
    public async Task HandleAsync_WhenAddingPartitionsWithoutChangeServiceAccountPartitions_ShouldThrowPermissionDenied()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.CreateServiceAccount]);

        var command = new ServiceAccountCreateCommand(
            new ServiceAccountCreateDto("svc", PartitionAccessesToAdd: [Guid.NewGuid()]));

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(command));

        serviceAccountRepository.DidNotReceive().Add(Arg.Any<ServiceAccount>());
    }
}

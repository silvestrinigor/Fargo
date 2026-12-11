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
using Fargo.Core.Informations;
using NSubstitute;

namespace Fargo.Application.Tests.ServiceAccounts;

public class ServiceAccountUpdateCommandHandlerTests
{
    private readonly IServiceAccountEventRepository serviceAccountEventRepository = Substitute.For<IServiceAccountEventRepository>();
    private readonly IServiceAccountRepository serviceAccountRepository = Substitute.For<IServiceAccountRepository>();
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly TestCurrentActor currentActor = new();

    private ServiceAccountUpdateCommandHandler CreateHandler()
        => new(
            ActorTestFactory.Resolver(userRepository, serviceAccountRepository),
            serviceAccountRepository,
            currentActor,
            serviceAccountEventRepository,
            TimeProvider.System);

    private static ServiceAccount ExistingAccount()
        => Actor.NewServiceAccount(new Nameid("svc"), new PasswordHash("hash")).ServiceAccount!;

    private void Existing(ServiceAccount account)
        => serviceAccountRepository.GetByGuidAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ServiceAccount?>(account));

    [Fact]
    public async Task HandleAsync_WhenUpdatingDescription_ShouldChangeIt()
    {
        var account = ExistingAccount();
        Existing(account);

        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditServiceAccount]);

        await CreateHandler().HandleAsync(new ServiceAccountUpdateCommand(
            account.ActorGuid, new ServiceAccountUpdateDto(Description: "CI runner")));

        Assert.Equal("CI runner", account.Actor.Description.Value);
    }

    [Fact]
    public async Task HandleAsync_WhenAccountNotFound_ShouldThrow()
    {
        serviceAccountRepository.GetByGuidAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ServiceAccount?>(null));

        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditServiceAccount]);

        var command = new ServiceAccountUpdateCommand(
            Guid.NewGuid(), new ServiceAccountUpdateDto(Description: "x"));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_WhenPermissionDenied_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        var command = new ServiceAccountUpdateCommand(
            Guid.NewGuid(), new ServiceAccountUpdateDto(Description: "x"));

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_WhenActorHasNoAccessToTheAccountPartition_ShouldThrowAccessDenied()
    {
        var global = Partition.CreateGlobalPartition(new Name("global"));
        var restricted = Partition.CreatePartition(new Name("restricted"), global);
        var account = ExistingAccount();
        account.Actor.AddPartition(restricted);

        Existing(account);

        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditServiceAccount]);

        var command = new ServiceAccountUpdateCommand(
            account.ActorGuid, new ServiceAccountUpdateDto(Description: "x"));

        await Assert.ThrowsAsync<ActorAccessDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(command));
    }
}

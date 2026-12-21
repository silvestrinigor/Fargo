using Fargo.Application.Common.Actors;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.ServiceAccounts;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Informations;
using NSubstitute;

namespace Fargo.Application.Tests.Common;

/// <summary>
/// Builds an <see cref="IActorRepository"/> backed by a mocked
/// <see cref="IUserRepository"/> so handler tests can obtain a <see cref="ResolvedActor"/>
/// with precise permissions and partition access.
/// </summary>
public static class ActorTestFactory
{
    // Lets a configured user actor have a writable set different from its readable set, which no method on
    // IUserRepository exposes on its own. Keyed by actor guid; absence means writable equals readable.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, IReadOnlyCollection<Guid>> WritableAccessOverrides = new();

    public static Guid ConfigureUserActor(
        IUserRepository userRepository,
        Guid? actorGuid = null,
        IReadOnlyCollection<ActionType>? permissions = null,
        IReadOnlyCollection<Guid>? partitionAccesses = null,
        IReadOnlyCollection<Guid>? writablePartitionAccesses = null)
    {
        var guid = actorGuid ?? Guid.NewGuid();

        // CreateUser yields an active user; only its existence and active flag matter here.
        var user = Actor.NewUser(new Nameid("tester")).User!;

        userRepository
            .GetByGuidAsync(guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<User?>(user));

        userRepository
            .GetAllActivePermissionsFromUserAsync(guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(permissions ?? []));

        userRepository
            .GetAllActivePartitionAccessGuidsFromUserAsync(guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                partitionAccesses ?? [FargoCoreWellKnowGuids.GlobalPartitionGuid]));

        userRepository
            .GetGrantedPartitionAccessGuidsFromUserAsync(guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                partitionAccesses ?? [FargoCoreWellKnowGuids.GlobalPartitionGuid]));

        if (writablePartitionAccesses is not null)
        {
            WritableAccessOverrides[guid] = writablePartitionAccesses;
        }

        return guid;
    }

    public static void ConfigureMissingActor(IUserRepository userRepository, Guid actorGuid)
    {
        userRepository
            .GetByGuidAsync(actorGuid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<User?>(null));
    }

    // User-actor tests do not exercise the service account repository, but the actor repository needs one.
    public static IActorRepository Resolver(IUserRepository userRepository)
        => Resolver(userRepository, Substitute.For<IServiceAccountRepository>());

    public static IActorRepository Resolver(
        IUserRepository userRepository,
        IServiceAccountRepository serviceAccountRepository)
        => new RepositoryBackedActorRepository(userRepository, serviceAccountRepository);

    /// <summary>
    /// Answers the actor port from the mocked repositories, without any caching.
    /// </summary>
    private sealed class RepositoryBackedActorRepository(
        IUserRepository userRepository,
        IServiceAccountRepository serviceAccountRepository) : IActorRepository
    {
        public async Task<ResolvedActor?> GetResolvedActorAsync(
            Guid actorGuid,
            ActorType actorType,
            CancellationToken cancellationToken = default)
        {
            if (actorType == ActorType.Service)
            {
                var service = await serviceAccountRepository.GetByGuidAsync(actorGuid, cancellationToken);

                if (service is null || !service.Actor.IsActive)
                {
                    return null;
                }

                var accesses = await serviceAccountRepository.GetAllActivePartitionAccessGuidsAsync(actorGuid, cancellationToken);

                return new ResolvedActor(
                    actorGuid, actorType, service.Actor.Permissions,
                    readablePartitionAccess: accesses,
                    writablePartitionAccess: accesses,
                    grantedPartitionAccess: service.Actor.PartitionAccesses.Select(a => a.PartitionGuid));
            }

            var user = await userRepository.GetByGuidAsync(actorGuid, cancellationToken);

            if (user is null || !user.Actor.IsActive)
            {
                return null;
            }

            var permissions = await userRepository.GetAllActivePermissionsFromUserAsync(actorGuid, cancellationToken);
            var partitionAccesses = await userRepository.GetAllActivePartitionAccessGuidsFromUserAsync(actorGuid, cancellationToken);

            var granted = await userRepository.GetGrantedPartitionAccessGuidsFromUserAsync(actorGuid, cancellationToken);

            var writable = WritableAccessOverrides.TryGetValue(actorGuid, out var writableOverride)
                ? writableOverride
                : partitionAccesses;

            return new ResolvedActor(
                actorGuid, actorType, permissions,
                readablePartitionAccess: partitionAccesses,
                writablePartitionAccess: writable,
                grantedPartitionAccess: granted);
        }
    }
}

public sealed class TestCurrentActor : ICurrentActor
{
    public Guid Guid { get; init; } = Guid.NewGuid();

    public ActorType ActorType { get; init; } = ActorType.User;

    public bool IsAuthenticated { get; init; } = true;
}

public static class UserGroupRepositoryStubs
{
    /// <summary>
    /// Makes the repository report these permissions as the ones <paramref name="userGroup"/> passes to
    /// its members (its own and its ancestors'), as the single recursive query does.
    /// </summary>
    public static void StubInheritedPermissions(
        this Core.Entities.UserGroups.IUserGroupRepository repository,
        Core.Entities.UserGroups.UserGroup userGroup,
        params ActionType[] permissions)
        => repository.GetInheritedPermissionsAsync(userGroup.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<ActionType>>(permissions));
}

using Fargo.Core.Common;
using Fargo.Core.Entities.Actors.ServiceAccounts;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Exceptions.Actors;
using Fargo.Core.Identity.Credentials;
using Fargo.Core.Informations;

namespace Fargo.Core.Entities.Actors;

/// <summary>
/// An identity that can authenticate and perform operations: either a human
/// <see cref="Users.User"/> or a machine <see cref="ServiceAccounts.ServiceAccount"/>.
/// </summary>
/// <remarks>
/// The kind-specific data lives in the owned <see cref="User"/> / <see cref="ServiceAccount"/>
/// satellite. The authorization state shared by every kind (permissions, partition membership
/// and direct partition accesses) lives on the actor itself.
/// </remarks>
public class Actor : Entity, IConcurrencyVersioned
{
    public ActorType ActorType { get; private init; } = ActorType.User;

    /// <summary>
    /// Username for a user actor, client identifier for a service account. Held in the entity name, validated as a
    /// <see cref="Nameid"/>. Unique, ignoring case, among actors of the same <see cref="ActorType"/>.
    /// </summary>
    public Nameid Nameid
    {
        get => new(Name!.Value.Value);
        set => Name = new Name(value.Value);
    }

    public bool IsActive { get; private set; } = true;

    /// <summary>
    /// <see langword="null"/> unless this actor is a user.
    /// </summary>
    public User? User { get; private set; }

    /// <summary>
    /// <see langword="null"/> unless this actor is a service account.
    /// </summary>
    public ServiceAccount? ServiceAccount { get; private set; }

    private bool IsAdminActor => Guid == FargoCoreWellKnowGuids.AdminUserGuid;

    private bool IsSystemActor => Guid == FargoCoreWellKnowGuids.SystemActorGuid;

    /// <summary>
    /// Permissions granted directly to the actor; those inherited from user groups are not included.
    /// </summary>
    public IReadOnlyCollection<ActionType> Permissions => [.. permissionGrants.Where(grant => !grant.IsDenied).Select(grant => grant.ActionType)];

    /// <summary>
    /// The persisted rows behind <see cref="Permissions"/>.
    /// </summary>
    public IReadOnlyCollection<ActorPermission> PermissionGrants => permissionGrants;

    private readonly List<ActorPermission> permissionGrants = [];

    /// <summary>
    /// Partitions the actor has been granted direct access to. Access inherited through the
    /// partition hierarchy is not represented here.
    /// </summary>
    public IReadOnlyCollection<ActorPartitionAccess> PartitionAccesses => partitionAccesses;

    private readonly List<ActorPartitionAccess> partitionAccesses = [];

    // Required by EF Core.
    private Actor()
    {
        EntityType = EntityType.Actor;
    }

    private Actor(ActorType actorType, Guid guid, Nameid nameid)
    {
        EntityType = EntityType.Actor;
        ActorType = actorType;
        Guid = guid;
        Nameid = nameid;
    }

    /// <summary>
    /// The user is always a member of the global partition; that membership cannot be removed.
    /// </summary>
    public static Actor NewUser(Nameid nameid)
    {
        var actor = new Actor(ActorType.User, Guid.NewGuid(), nameid);
        actor.AddPartition(FargoCoreWellKnowGuids.GlobalPartitionGuid);

        actor.User = User.CreateUser(actor);

        return actor;
    }

    /// <summary>
    /// Creates the built-in administrator, a member of the global partition with explicit access
    /// to it and a member of the administrators user group. These cannot be revoked.
    /// </summary>
    public static Actor NewAdministratorUser(Nameid nameid)
    {
        var actor = new Actor(ActorType.User, FargoCoreWellKnowGuids.AdminUserGuid, nameid);
        actor.AddPartition(FargoCoreWellKnowGuids.GlobalPartitionGuid);

        actor.User = User.CreateAdministratorUser(actor);

        actor.AddPartitionAccess(FargoCoreWellKnowGuids.GlobalPartitionGuid);

        return actor;
    }

    /// <summary>
    /// Unlike a user, a service account has no mandatory global-partition membership.
    /// </summary>
    public static Actor NewServiceAccount(Nameid clientId, PasswordHash secretHash)
    {
        var actor = new Actor(ActorType.Service, Guid.NewGuid(), clientId);

        actor.ServiceAccount = ServiceAccount.Create(actor, secretHash);

        return actor;
    }

    /// <summary>
    /// Creates the built-in System actor: the application itself, for its native background services. It has a fixed
    /// identifier, no satellite, no permissions and no partitions, cannot sign in, and cannot be edited or deleted.
    /// Seeded once by the database migration.
    /// </summary>
    public static Actor NewSystemActor(Nameid nameid)
        => new(ActorType.System, FargoCoreWellKnowGuids.SystemActorGuid, nameid);

    /// <exception cref="FargoCoreException">The actor is the built-in System actor.</exception>
    private void ThrowIfSystemActor(string action)
    {
        if (IsSystemActor)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ActorSystemCannotBeModified,
                $"The built-in System actor cannot be {action}.",
                FargoErrorType.InvalidOperation);
        }
    }

    public void Activate() => IsActive = true;

    /// <exception cref="FargoCoreException">The actor is the built-in administrator.</exception>
    public void Deactivate()
    {
        ThrowIfSystemActor("deactivated");

        if (IsAdminActor)
        {
            throw new FargoCoreException(
                FargoErrorCodes.UserAdminCannotBeDeactivated,
                $"Cannot deactivate the admin user '{FargoCoreWellKnowGuids.AdminUserGuid}'.",
                FargoErrorType.InvalidOperation);
        }

        IsActive = false;
    }

    /// <summary>
    /// Grants or denies the permission. An existing record for the same action is updated. Does nothing new if it
    /// already matches.
    /// </summary>
    public void AddPermission(ActionType action, bool isDenied = false)
    {
        ThrowIfSystemActor("granted a permission");

        var existing = permissionGrants.FirstOrDefault(grant => grant.ActionType == action);

        if (existing is null)
        {
            permissionGrants.Add(new ActorPermission(this, action, isDenied));
        }
        else
        {
            existing.SetDenied(isDenied);
        }
    }

    /// <exception cref="FargoCoreException">The actor is the built-in administrator.</exception>
    public void RemovePermission(ActionType action)
    {
        if (IsAdminActor)
        {
            throw new UserAdminPermissionCannotBeRevokedFargoCoreException(action);
        }

        permissionGrants.RemoveAll(grant => grant.ActionType == action);
    }

    /// <summary>
    /// The actor must satisfy its kind's rules before it is placed in a partition.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The actor is the built-in System actor, or it is the administrator and the partition is not the global partition.
    /// </exception>
    protected override void ValidateAddPartition(Partition partition)
    {
        ThrowIfSystemActor("given a partition");

        if (IsAdminActor && !partition.IsGlobalPartition)
        {
            throw new FargoCoreException(
                FargoErrorCodes.UserAdminPartitionMustBeGlobal,
                $"Cannot associate the admin user '{FargoCoreWellKnowGuids.AdminUserGuid}' with the non-global partition '{partition.Guid}'.",
                FargoErrorType.InvalidOperation);
        }
    }

    /// <exception cref="FargoCoreException">
    /// The partition is the global partition and the actor is a user (it is mandatory for users).
    /// </exception>
    protected override void ValidateRemovePartition(Guid partitionGuid)
    {
        if (ActorType == ActorType.User && partitionGuid == FargoCoreWellKnowGuids.GlobalPartitionGuid)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ActorGlobalPartitionRequired,
                $"The global partition '{FargoCoreWellKnowGuids.GlobalPartitionGuid}' is mandatory and cannot be removed from the actor '{Guid}'.",
                FargoErrorType.InvalidOperation);
        }
    }

    public void AddPartitionAccess(Partition partition, PartitionAccessType accessType = PartitionAccessType.ReadAndWrite, bool isDenied = false)
    {
        ArgumentNullException.ThrowIfNull(partition);

        ThrowIfSystemActor("given partition access");

        var existing = partitionAccesses.FirstOrDefault(x => x.PartitionGuid == partition.Guid);

        if (existing is null)
        {
            partitionAccesses.Add(new ActorPartitionAccess(this, partition, accessType, isDenied));
        }
        else
        {
            existing.Set(accessType, isDenied);
        }
    }

    // Avoids loading the partition when only a well-known identifier is needed.
    internal void AddPartitionAccess(Guid partitionGuid, PartitionAccessType accessType = PartitionAccessType.ReadAndWrite, bool isDenied = false)
    {
        if (partitionGuid == Guid.Empty)
        {
            throw new ArgumentException(
                "Partition GUID cannot be empty.",
                nameof(partitionGuid));
        }

        var existing = partitionAccesses.FirstOrDefault(x => x.PartitionGuid == partitionGuid);

        if (existing is null)
        {
            partitionAccesses.Add(new ActorPartitionAccess(this, partitionGuid, accessType, isDenied));
        }
        else
        {
            existing.Set(accessType, isDenied);
        }
    }

    /// <exception cref="FargoCoreException">
    /// The actor is the administrator and the partition is the global partition.
    /// </exception>
    public void RemovePartitionAccess(Guid partitionGuid)
    {
        if (IsAdminActor && partitionGuid == FargoCoreWellKnowGuids.GlobalPartitionGuid)
        {
            throw new FargoCoreException(
                FargoErrorCodes.UserAdminGlobalAccessCannotBeRevoked,
                $"Cannot revoke the admin user '{FargoCoreWellKnowGuids.AdminUserGuid}' access to the global partition '{FargoCoreWellKnowGuids.GlobalPartitionGuid}'.",
                FargoErrorType.InvalidOperation);
        }

        partitionAccesses.RemoveAll(p => p.PartitionGuid == partitionGuid);
    }

    /// <exception cref="FargoCoreException">The actor is the built-in administrator.</exception>
    public void ValidateCanBeDeleted()
    {
        if (IsAdminActor)
        {
            throw new FargoCoreException(
                FargoErrorCodes.UserAdminCannotBeDeleted,
                $"The admin user '{Guid}' cannot be deleted.",
                FargoErrorType.InvalidOperation);
        }
    }
}

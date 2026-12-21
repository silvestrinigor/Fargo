using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Exceptions.UserGroups;
using Fargo.Core.Informations;

namespace Fargo.Core.Entities.UserGroups;

/// <summary>
/// A set of permissions granted to its members, scoped by partitions.
/// </summary>
/// <remarks>
/// A user may access the group only if they have access to at least one of its partitions,
/// subject to additional authorization rules.
///
/// Every group is associated with the global partition, which cannot be removed. The built-in
/// administrators group is restricted to the global partition, cannot be associated with any other
/// one, and has explicit access to it that cannot be revoked.
/// </remarks>
public class UserGroup : Entity, IConcurrencyVersioned
{
    public bool IsActive { get; private set; } = true;

    public bool IsAdministrators => Guid == FargoCoreWellKnowGuids.AdministratorsUserGroupGuid;

    /// <summary>
    /// The group's identifier. Held in the entity name, validated as a <see cref="Nameid"/>.
    /// </summary>
    public Nameid Nameid
    {
        get => new(Name!.Value.Value);
        set => Name = new Name(value.Value);
    }

    /// <summary>
    /// <see langword="null"/> for a root group.
    /// </summary>
    public Guid? ParentUserGroupGuid { get; private set; }

    public UserGroup? ParentUserGroup { get; private set; }

    public IReadOnlyCollection<ActionType> Permissions => [.. permissionGrants.Where(grant => !grant.IsDenied).Select(grant => grant.ActionType)];

    /// <summary>
    /// The persisted rows behind <see cref="Permissions"/>.
    /// </summary>
    public IReadOnlyCollection<UserGroupPermission> PermissionGrants => permissionGrants;

    private readonly List<UserGroupPermission> permissionGrants = [];

    /// <summary>
    /// The partitions members are granted direct access to; access to descendant partitions is
    /// inherited through the hierarchy. Distinct from the group's own partition membership.
    /// </summary>
    public IReadOnlyCollection<UserGroupPartitionAccess> PartitionAccesses => partitionAccesses;

    private readonly List<UserGroupPartitionAccess> partitionAccesses = [];

    // Required by EF Core. Every group is associated with the global partition from creation.
    private UserGroup()
    {
        EntityType = EntityType.UserGroup;

        AddPartition(FargoCoreWellKnowGuids.GlobalPartitionGuid);
    }

    public static UserGroup CreateUserGroup(Nameid nameid)
    {
        var usergroup = new UserGroup
        {
            Nameid = nameid
        };

        return usergroup;
    }

    /// <summary>
    /// Creates the built-in administrators group, with explicit access to the global partition that
    /// cannot be revoked.
    /// </summary>
    public static UserGroup CreateAdministratorsUserGroup(Nameid nameid)
    {
        var administratorsUsergroup = new UserGroup
        {
            Guid = FargoCoreWellKnowGuids.AdministratorsUserGroupGuid,
            Nameid = nameid
        };

        administratorsUsergroup.AddPartitionAccess(FargoCoreWellKnowGuids.GlobalPartitionGuid);

        return administratorsUsergroup;
    }

    /// <summary>
    /// Does nothing if the access already exists.
    /// </summary>
    public void AddPartitionAccess(Partition partition, PartitionAccessType accessType = PartitionAccessType.ReadAndWrite, bool isDenied = false)
    {
        ArgumentNullException.ThrowIfNull(partition);

        ValidateAddPartition(partition);

        var existing = partitionAccesses.FirstOrDefault(p => p.PartitionGuid == partition.Guid);

        if (existing is null)
        {
            partitionAccesses.Add(new UserGroupPartitionAccess(this, partition, accessType, isDenied));
        }
        else
        {
            existing.Set(accessType, isDenied);
        }
    }

    internal void AddPartitionAccess(Guid partitionGuid, PartitionAccessType accessType = PartitionAccessType.ReadAndWrite, bool isDenied = false)
    {
        if (partitionGuid == Guid.Empty)
        {
            throw new ArgumentException(
                "Partition GUID cannot be empty.",
                nameof(partitionGuid));
        }

        var existing = partitionAccesses.FirstOrDefault(p => p.PartitionGuid == partitionGuid);

        if (existing is null)
        {
            partitionAccesses.Add(new UserGroupPartitionAccess(this, partitionGuid, accessType, isDenied));
        }
        else
        {
            existing.Set(accessType, isDenied);
        }
    }

    /// <summary>
    /// Does nothing if the group has no such access.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// Attempting to revoke the administrators group's access to the global partition.
    /// </exception>
    public void RemovePartitionAccess(Guid partitionGuid)
    {
        if (IsAdministrators && partitionGuid == FargoCoreWellKnowGuids.GlobalPartitionGuid)
        {
            throw new FargoCoreException(
                FargoErrorCodes.UserGroupAdministratorsGlobalAccessCannotBeRevoked,
                $"Cannot revoke the administrators user group '{FargoCoreWellKnowGuids.AdministratorsUserGroupGuid}' access to the global partition '{FargoCoreWellKnowGuids.GlobalPartitionGuid}'.",
                FargoErrorType.InvalidOperation);
        }

        partitionAccesses.RemoveAll(p => p.PartitionGuid == partitionGuid);
    }

    /// <summary>
    /// The administrators group may only be associated with the global partition.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// Associating the administrators group with a non-global partition.
    /// </exception>
    protected override void ValidateAddPartition(Partition partition)
    {
        if (IsAdministrators && !partition.IsGlobalPartition)
        {
            throw new FargoCoreException(
                FargoErrorCodes.UserGroupAdministratorsPartitionMustBeGlobal,
                $"Cannot associate the administrators user group '{FargoCoreWellKnowGuids.AdministratorsUserGroupGuid}' with the non-global partition '{partition.Guid}'.",
                FargoErrorType.InvalidOperation);
        }
    }

    /// <exception cref="FargoCoreException">The partition is the global partition.</exception>
    protected override void ValidateRemovePartition(Guid partitionGuid)
    {
        if (partitionGuid == FargoCoreWellKnowGuids.GlobalPartitionGuid)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ActorGlobalPartitionRequired,
                $"The global partition '{FargoCoreWellKnowGuids.GlobalPartitionGuid}' is mandatory and cannot be removed from the user group '{Guid}'.",
                FargoErrorType.InvalidOperation);
        }
    }

    /// <summary>
    /// Does nothing if the permission is already granted.
    /// </summary>
    public void AddPermission(ActionType action, bool isDenied = false)
    {
        var existing = permissionGrants.FirstOrDefault(grant => grant.ActionType == action);

        if (existing is null)
        {
            permissionGrants.Add(new UserGroupPermission(this, action, isDenied));
        }
        else
        {
            existing.SetDenied(isDenied);
        }
    }

    /// <exception cref="FargoCoreException">The group is the administrators group.</exception>
    public void RemovePermission(ActionType action)
    {
        if (IsAdministrators)
        {
            throw new UserGroupAdministratorsPermissionCannotBeRevokedFargoCoreException(action);
        }

        permissionGrants.RemoveAll(grant => grant.ActionType == action);
    }

    public void Activate()
    {
        IsActive = true;
    }

    /// <exception cref="FargoCoreException">The group is the administrators group.</exception>
    public void Deactivate()
    {
        if (IsAdministrators)
        {
            throw new FargoCoreException(
                FargoErrorCodes.UserGroupAdministratorsCannotBeDeactivated,
                $"Cannot deactivate the administrators user group '{FargoCoreWellKnowGuids.AdministratorsUserGroupGuid}'.",
                FargoErrorType.InvalidOperation);
        }

        IsActive = false;
    }

    /// <summary>
    /// Checks only what this group can tell on its own; the presence of child groups is checked by
    /// <see cref="UserGroupService"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">The group is the built-in administrators group.</exception>
    public void ValidateCanBeDeleted()
    {
        if (IsAdministrators)
        {
            throw new FargoCoreException(
                FargoErrorCodes.UserGroupAdministratorsCannotBeDeleted,
                $"The administrators user group '{Guid}' cannot be deleted.",
                FargoErrorType.InvalidOperation);
        }
    }

    /// <summary>
    /// Does <b>not</b> detect circular hierarchies; validate with
    /// <see cref="UserGroupService"/> first.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The group is the administrators group, or <paramref name="parentUserGroup"/> is itself.
    /// </exception>
    public void SetParentUserGroup(UserGroup parentUserGroup)
    {
        ArgumentNullException.ThrowIfNull(parentUserGroup);

        if (IsAdministrators)
        {
            throw new FargoCoreException(
                FargoErrorCodes.UserGroupAdministratorsCannotHaveParent,
                $"Administrators user group '{FargoCoreWellKnowGuids.AdministratorsUserGroupGuid}' cannot be added inside another user group '{parentUserGroup.Guid}'.",
                FargoErrorType.InvalidOperation);
        }

        if (parentUserGroup.Guid == Guid)
        {
            throw new FargoCoreException(
                FargoErrorCodes.UserGroupOwnParent,
                $"The user group '{Guid}' cannot be its own parent.",
                FargoErrorType.InvalidOperation);
        }

        ParentUserGroup = parentUserGroup;
        ParentUserGroupGuid = parentUserGroup.Guid;
    }

    public void RemoveFromParentUserGroup()
    {
        ParentUserGroup = null;
        ParentUserGroupGuid = null;
    }
}

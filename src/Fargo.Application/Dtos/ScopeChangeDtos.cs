using Fargo.Core.Entities.Actors;
using Fargo.Core.Identity.Credentials;

namespace Fargo.Application.Dtos;

/// <summary>
/// Request body of the dedicated user-group membership endpoint. At least one group must be given,
/// and none may be in both lists.
/// </summary>
public sealed record UserGroupsChangeDto(
    IReadOnlyCollection<Guid>? UserGroupsToAdd = null,
    IReadOnlyCollection<Guid>? UserGroupsToRemove = null
);

/// <summary>
/// One partition-access change: the partition, how much it grants (<see cref="AccessType"/>) and whether it is
/// an explicit deny rather than a grant. A deny overrides access the target would otherwise inherit from a user
/// group.
/// </summary>
public sealed record PartitionAccessChange(
    Guid PartitionGuid,
    PartitionAccessType AccessType = PartitionAccessType.ReadAndWrite,
    bool Deny = false
);

/// <summary>
/// Request body of the dedicated partition endpoints. Membership is the partitions the target belongs to;
/// access is the partitions it may reach, each set with an access type and as a grant or a deny. At least one
/// list must be given; no partition may be in both the membership add and remove lists, nor in both the access
/// set and the access clear lists.
/// </summary>
public sealed record PartitionsChangeDto(
    IReadOnlyCollection<Guid>? PartitionsToAdd = null,
    IReadOnlyCollection<Guid>? PartitionsToRemove = null,
    IReadOnlyCollection<PartitionAccessChange>? PartitionAccessesToSet = null,
    IReadOnlyCollection<Guid>? PartitionAccessesToRemove = null
);

/// <summary>
/// Request body of the dedicated partition endpoints of articles and items, which belong to partitions
/// but have no partition access of their own. At least one partition must be given, and none may be in
/// both lists.
/// </summary>
public sealed record PartitionMembershipsChangeDto(
    IReadOnlyCollection<Guid>? PartitionsToAdd = null,
    IReadOnlyCollection<Guid>? PartitionsToRemove = null
);

public sealed record ParentUserGroupDto(Guid ParentUserGroupGuid);

public sealed record ParentPartitionDto(Guid ParentPartitionGuid);

public sealed record PasswordResetDto(Password Password);

/// <summary>
/// How long a user's password stays valid by default. The period is not named after the password so
/// the audit log does not redact it.
/// </summary>
public sealed record PasswordExpirationDto(TimeSpan ExpirationPeriod);

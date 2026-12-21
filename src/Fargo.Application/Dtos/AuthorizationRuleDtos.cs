using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Dtos;

/// <summary>
/// One permission rule stored directly on an actor or user group; a deny blocks a grant inherited elsewhere.
/// </summary>
public sealed record PermissionRuleDto(ActionType Permission, bool Deny);

/// <summary>
/// One partition-access rule stored directly on an actor or user group, with its access level and grant/deny state.
/// </summary>
public sealed record PartitionAccessRuleDto(
    Guid PartitionGuid,
    PartitionAccessType AccessType,
    bool Deny);

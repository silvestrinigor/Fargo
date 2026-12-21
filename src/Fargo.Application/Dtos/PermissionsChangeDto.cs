using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Dtos;

/// <summary>
/// Request body of the dedicated permission endpoints: the permissions to grant, to explicitly deny and
/// to clear in one request. A grant and a deny both create an explicit record (a deny overrides a grant
/// inherited from a user group); clearing removes the record so any inherited one applies again. At least
/// one list must be given, and no permission may appear in more than one of them.
/// </summary>
public sealed record PermissionsChangeDto(
    IReadOnlyCollection<ActionType>? PermissionsToGrant = null,
    IReadOnlyCollection<ActionType>? PermissionsToDeny = null,
    IReadOnlyCollection<ActionType>? PermissionsToRemove = null
);

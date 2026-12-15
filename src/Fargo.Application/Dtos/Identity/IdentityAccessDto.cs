using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Dtos.Identity;

/// <summary>
/// What the authenticated actor is allowed to do and reach.
/// </summary>
/// <param name="Permissions">The effective permissions, including those inherited from user groups.</param>
/// <param name="Partitions">
/// The partitions the actor can access, expanded down the partition tree: the granted partitions and their descendants.
/// </param>
public sealed record IdentityAccessDto(
    Guid Guid,
    ActorType ActorType,
    IReadOnlyCollection<ActionType> Permissions,
    IReadOnlyCollection<Guid> Partitions
);

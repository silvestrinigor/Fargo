using Fargo.Core.Common;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Informations;
using System.Linq.Expressions;

namespace Fargo.Application.Dtos.Identity;

/// <summary>
/// The authenticated user, as the user sees themselves: who they are and when the password must change.
/// </summary>
/// <param name="PasswordChangeRequiredAt">
/// When the user has to change the password, or <see langword="null"/> when no change is due.
/// </param>
public sealed record IdentityMeDto(
    Guid Guid,
    Nameid Nameid,
    FirstName? FirstName,
    LastName? LastName,
    Description Description,
    bool IsAdmin,
    DateTimeOffset? PasswordChangeRequiredAt
);

public static class IdentityMeDtoMappings
{
    public static readonly Expression<Func<User, IdentityMeDto>> Projection = user => new IdentityMeDto(
        user.ActorGuid,
        new Nameid((string)user.Actor.Name),
        user.FirstName,
        user.LastName,
        user.Actor.Description,
        user.ActorGuid == FargoCoreWellKnowGuids.AdminUserGuid,
        user.Authentication.RequirePasswordChangeAt);
}

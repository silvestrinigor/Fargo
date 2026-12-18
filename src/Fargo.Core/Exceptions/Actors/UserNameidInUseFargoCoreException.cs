using Fargo.Core.Common;
using Fargo.Core.Informations;

namespace Fargo.Core.Exceptions.Actors;

/// <summary>
/// A user nameid that another user already has.
/// </summary>
public sealed class UserNameidInUseFargoCoreException(Nameid nameid)
    : FargoCoreException(
        FargoErrorCodes.UserNameidInUse,
        $"A user with Nameid '{nameid}' already exists.",
        FargoErrorType.Conflict)
{
    public Nameid Nameid { get; } = nameid;
}

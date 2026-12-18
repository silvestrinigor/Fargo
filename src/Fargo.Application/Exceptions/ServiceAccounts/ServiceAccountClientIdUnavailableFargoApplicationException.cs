using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;

namespace Fargo.Application.Exceptions.ServiceAccounts;

public sealed class ServiceAccountClientIdUnavailableFargoApplicationException(string clientId)
    : FargoApplicationException(
        FargoErrorCodes.ServiceAccountClientIdInUse,
        $"The client id '{clientId}' is already in use.",
        FargoErrorType.Conflict)
{
    public string ClientId { get; } = clientId;
}

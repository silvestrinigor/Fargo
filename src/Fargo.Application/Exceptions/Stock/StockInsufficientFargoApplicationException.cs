using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;

namespace Fargo.Application.Exceptions.Stock;

/// <summary>
/// A container that holds less of an article than an operation needs.
/// </summary>
public sealed class StockInsufficientFargoApplicationException(
    Guid containerGuid,
    Guid articleGuid,
    double available,
    double needed)
    : FargoApplicationException(
        FargoErrorCodes.StockInsufficient,
        $"Container '{containerGuid}' holds {available} of article '{articleGuid}', but {needed} are needed.",
        FargoErrorType.InvalidOperation)
{
    public Guid ContainerGuid { get; } = containerGuid;

    public Guid ArticleGuid { get; } = articleGuid;

    public double Available { get; } = available;

    public double Needed { get; } = needed;
}

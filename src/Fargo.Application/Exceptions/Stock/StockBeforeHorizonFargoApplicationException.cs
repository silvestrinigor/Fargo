using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;

namespace Fargo.Application.Exceptions.Stock;

/// <summary>
/// A stock event dated before the stock history horizon of its article.
/// </summary>
public sealed class StockBeforeHorizonFargoApplicationException(Guid articleGuid, DateTimeOffset horizon)
    : FargoApplicationException(
        FargoErrorCodes.StockBeforeHorizon,
        $"The event cannot be dated before {horizon:O}, the stock history horizon of article '{articleGuid}': "
        + "older stock events were compacted into opening balances by event retention.",
        FargoErrorType.InvalidOperation)
{
    public Guid ArticleGuid { get; } = articleGuid;

    public DateTimeOffset Horizon { get; } = horizon;
}

using Fargo.Core.Common;

namespace Fargo.Application.Common.Exceptions;

/// <summary>
/// The error for a point-in-time stock query before the stock history horizon, the cutoff of the latest compaction of
/// event-tracked stock.
/// </summary>
public static class StockHistoryHorizon
{
    public static FargoApplicationException Before(DateTimeOffset instant, DateTimeOffset horizon)
        => new(
            $"Stock at {instant:O} is not known: event retention compacted the stock events before {horizon:O} into "
            + "opening balances. Ask for an instant at or after the horizon.",
            FargoErrorType.InvalidOperation);
}

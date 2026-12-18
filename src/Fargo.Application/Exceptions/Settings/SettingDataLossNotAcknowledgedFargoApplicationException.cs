using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;

namespace Fargo.Application.Exceptions.Settings;

/// <summary>
/// A retention change that deletes existing data, sent without acknowledging the loss.
/// </summary>
public sealed class SettingDataLossNotAcknowledgedFargoApplicationException(TimeSpan retention)
    : FargoApplicationException(
        FargoErrorCodes.SettingDataLossNotAcknowledged,
        $"Data older than {retention.TotalDays:0.##} days exists and the next retention run deletes it. "
        + "Set acknowledgeDataLoss to true to confirm.",
        FargoErrorType.InvalidOperation)
{
    public TimeSpan Retention { get; } = retention;
}

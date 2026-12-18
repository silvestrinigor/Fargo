using Fargo.Core.Common;
using Fargo.Core.Settings;

namespace Fargo.Core.Exceptions.Settings;

/// <summary>
/// A retention setting outside the allowed range of days.
/// </summary>
public sealed class SettingRetentionOutOfRangeFargoCoreException(SettingKey key, TimeSpan minimum, TimeSpan maximum)
    : FargoCoreException(
        FargoErrorCodes.SettingRetentionOutOfRange,
        $"The value of {key} must be between {minimum.TotalDays:0} and {maximum.TotalDays:0} days.",
        FargoErrorType.InvalidOperation)
{
    public SettingKey Key { get; } = key;

    public TimeSpan Minimum { get; } = minimum;

    public TimeSpan Maximum { get; } = maximum;
}

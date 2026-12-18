using Fargo.Core.Common;
using Fargo.Core.Settings;

namespace Fargo.Core.Exceptions.Settings;

/// <summary>
/// A setting key value outside <see cref="SettingKey"/>.
/// </summary>
public sealed class SettingKeyUnknownFargoCoreException(SettingKey key)
    : FargoCoreException(
        FargoErrorCodes.SettingKeyUnknown,
        $"Unknown setting key '{key}'.",
        FargoErrorType.InvalidOperation)
{
    public SettingKey Key { get; } = key;
}

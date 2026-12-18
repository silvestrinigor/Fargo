using Fargo.Core.Common;
using Fargo.Core.Settings;

namespace Fargo.Core.Exceptions.Settings;

/// <summary>
/// A scope given to a setting that takes none.
/// </summary>
public sealed class SettingScopeNotAllowedFargoCoreException(SettingKey key)
    : FargoCoreException(
        FargoErrorCodes.SettingScopeNotAllowed,
        $"{key} takes no scope.",
        FargoErrorType.InvalidOperation)
{
    public SettingKey Key { get; } = key;
}

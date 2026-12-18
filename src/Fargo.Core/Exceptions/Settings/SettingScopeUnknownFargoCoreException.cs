using Fargo.Core.Common;
using Fargo.Core.Events;

namespace Fargo.Core.Exceptions.Settings;

/// <summary>
/// A setting scope value outside <see cref="EventType"/>.
/// </summary>
public sealed class SettingScopeUnknownFargoCoreException(EventType scope)
    : FargoCoreException(
        FargoErrorCodes.SettingScopeUnknown,
        $"Unknown event type '{scope}'.",
        FargoErrorType.InvalidOperation)
{
    public EventType Scope { get; } = scope;
}

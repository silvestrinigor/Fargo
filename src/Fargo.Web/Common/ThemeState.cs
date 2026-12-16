using Microsoft.FluentUI.AspNetCore.Components;

namespace Fargo.Web.Common;

/// <summary>
/// The appearance mode (system, light or dark) shared across the circuit, so the switcher in the header and the
/// <c>FluentDesignTheme</c> in the layout stay in step.
/// </summary>
/// <remarks>
/// The value is persisted by <c>FluentDesignTheme</c> through its <c>StorageName</c>; this only holds the current
/// choice in memory and notifies the parts that show or apply it.
/// </remarks>
public sealed class ThemeState
{
    public DesignThemeModes Mode { get; private set; } = DesignThemeModes.System;

    public event Action? Changed;

    /// <summary>Sets the mode and notifies subscribers. Does nothing when the mode is unchanged, so it cannot loop.</summary>
    public void Set(DesignThemeModes mode)
    {
        if (Mode == mode)
        {
            return;
        }

        Mode = mode;
        Changed?.Invoke();
    }
}

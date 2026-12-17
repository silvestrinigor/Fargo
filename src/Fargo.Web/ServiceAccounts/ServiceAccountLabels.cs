using Fargo.Web.Resources;
using Microsoft.Extensions.Localization;

namespace Fargo.Web.ServiceAccounts;

/// <summary>
/// Display text for the numeric enums of the service account contract, from
/// <c>Resources/ServiceAccountText.resx</c>.
/// </summary>
public static class ServiceAccountLabels
{
    /// <summary>The service account event types, from <c>Fargo.Core.Events.ServiceAccountEventType</c>.</summary>
    public static string EventType(IStringLocalizer<ServiceAccountText> text, int value) => value switch
    {
        1 => text["Event_Created"],
        2 => text["Event_Edited"],
        3 => text["Event_Activated"],
        4 => text["Event_Deactivated"],
        5 => text["Event_PermissionsChanged"],
        6 => text["Event_PartitionsChanged"],
        7 => text["Event_SecretRotated"],
        _ => text["Event_Unknown"]
    };
}

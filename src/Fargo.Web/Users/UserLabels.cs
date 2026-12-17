using Fargo.Web.Resources;
using Microsoft.Extensions.Localization;

namespace Fargo.Web.Users;

/// <summary>
/// Display text for the numeric event-type enums of the user and user-group contracts, from
/// <c>Resources/UserText.resx</c>.
/// </summary>
public static class UserLabels
{
    /// <summary>The user event types, from <c>Fargo.Core.Events.UserEventType</c>.</summary>
    public static string UserEventType(IStringLocalizer<UserText> text, int value) => value switch
    {
        1 => text["Event_Created"],
        2 => text["Event_Edited"],
        3 => text["Event_Activated"],
        4 => text["Event_Deactivated"],
        5 => text["Event_PermissionsChanged"],
        6 => text["Event_User_GroupsChanged"],
        7 => text["Event_PartitionsChanged"],
        8 => text["Event_User_PasswordReset"],
        9 => text["Event_User_PasswordExpirationChanged"],
        _ => text["Event_Unknown"]
    };

    /// <summary>The user group event types, from <c>Fargo.Core.Events.UserGroupEventType</c>.</summary>
    public static string UserGroupEventType(IStringLocalizer<UserText> text, int value) => value switch
    {
        1 => text["Event_Created"],
        2 => text["Event_Edited"],
        3 => text["Event_Activated"],
        4 => text["Event_Deactivated"],
        5 => text["Event_PermissionsChanged"],
        6 => text["Event_PartitionsChanged"],
        7 => text["Event_Group_ParentChanged"],
        _ => text["Event_Unknown"]
    };
}

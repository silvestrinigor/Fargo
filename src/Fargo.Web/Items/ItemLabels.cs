using Fargo.Web.Resources;
using Microsoft.Extensions.Localization;

namespace Fargo.Web.Items;

/// <summary>
/// The words for item values, from <c>Resources/ItemText.resx</c>.
/// </summary>
public static class ItemLabels
{
    public static string Status(IStringLocalizer<ItemText> text, int status) => status switch
    {
        ItemStatuses.Active => text["Status_Active"],
        ItemStatuses.Lost => text["Status_Lost"],
        ItemStatuses.Consumed => text["Status_Consumed"],
        _ => text["Status_Unknown"]
    };

    /// <summary>The capacity bands, from <c>Fargo.Core.Events.CapacityBand</c>.</summary>
    public static string Band(IStringLocalizer<ItemText> text, int band) => band switch
    {
        StockView.BandNone => text["Band_None"],
        StockView.BandHalf => text["Band_Half"],
        StockView.BandHigh => text["Band_High"],
        StockView.BandCritical => text["Band_Critical"],
        StockView.BandReached => text["Band_Reached"],
        StockView.BandExceeded => text["Band_Exceeded"],
        _ => text["Band_Unknown"]
    };

    /// <summary>The item event types, from <c>Fargo.Core.Events.ItemEventType</c>.</summary>
    public static string EventType(IStringLocalizer<ItemText> text, int value) => value switch
    {
        1 => text["Event_CapacityChanged"],
        2 => text["Event_PartitionsChanged"],
        3 => text["Event_Created"],
        4 => text["Event_Moved"],
        5 => text["Event_Lost"],
        6 => text["Event_Found"],
        7 => text["Event_Expired"],
        8 => text["Event_Consumed"],
        9 => text["Event_Restored"],
        10 => text["Event_Fixed"],
        11 => text["Event_Unfixed"],
        _ => text["Event_Unknown"]
    };
}

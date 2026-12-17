using Fargo.Web.Resources;
using Microsoft.Extensions.Localization;

namespace Fargo.Web.Items;

/// <summary>
/// The words for stock events, from <c>Resources/ItemText.resx</c>.
/// </summary>
public static class StockEventLabels
{
    /// <summary>The stock event types, from <c>Fargo.Core.Events.StockEventType</c>.</summary>
    public static string EventType(IStringLocalizer<ItemText> text, int value) => value switch
    {
        1 => text["StockType_Added"],
        2 => text["StockType_Removed"],
        3 => text["StockType_MovedTo"],
        4 => text["StockType_MovedFrom"],
        5 => text["StockType_Lost"],
        6 => text["StockType_Found"],
        7 => text["StockType_Consumed"],
        8 => text["StockType_Produced"],
        9 => text["StockType_OpeningBalance"],
        _ => text["StockType_Unknown"]
    };

    public static string Kind(IStringLocalizer<ItemText> text, StockEventKind kind) => kind switch
    {
        StockEventKind.Add => text["StockKind_Add"],
        StockEventKind.Remove => text["StockKind_Remove"],
        StockEventKind.Move => text["StockKind_Move"],
        StockEventKind.Lost => text["StockKind_Lost"],
        StockEventKind.Found => text["StockKind_Found"],
        _ => string.Empty
    };
}

/// <summary>What the record-stock-event dialog needs: the container, and the kinds the user may record.</summary>
public sealed record StockEventDialogInput(Guid ContainerGuid, IReadOnlyList<StockEventKind> AllowedKinds);

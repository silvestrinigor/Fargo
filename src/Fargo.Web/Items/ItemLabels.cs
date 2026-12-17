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
}

using Fargo.Web.Resources;
using Microsoft.Extensions.Localization;

namespace Fargo.Web.SupplyOrders;

/// <summary>
/// The words for supply order values, from <c>Resources/SupplyOrderText.resx</c>.
/// </summary>
public static class SupplyOrderLabels
{
    public static string Status(IStringLocalizer<SupplyOrderText> text, int status) => status switch
    {
        SupplyOrderStatuses.Draft => text["Status_Draft"],
        SupplyOrderStatuses.Placed => text["Status_Placed"],
        SupplyOrderStatuses.PartiallyReceived => text["Status_PartiallyReceived"],
        SupplyOrderStatuses.Received => text["Status_Received"],
        SupplyOrderStatuses.Closed => text["Status_Closed"],
        SupplyOrderStatuses.Cancelled => text["Status_Cancelled"],
        _ => text["Status_Unknown"]
    };
}

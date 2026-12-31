using Fargo.Web.Common;
using Fargo.Web.Resources;

namespace Fargo.Web.SupplyOrders;

/// <summary>
/// The explanations behind the information buttons of the Supply Orders page. The text is in
/// <c>Resources/SupplyOrderText.resx</c> (<c>Help_{Name}_Title</c>, <c>Help_{Name}_P{n}</c>).
/// </summary>
/// <remarks>Kept in line with <c>docs/concepts/supply-orders.md</c>.</remarks>
public static class SupplyOrderHelp
{
    public static readonly HelpTopic List = HelpTopic.Localized<SupplyOrderText>("List", 2);

    public static readonly HelpTopic General = HelpTopic.Localized<SupplyOrderText>("General", 2);

    public static readonly HelpTopic Lines = HelpTopic.Localized<SupplyOrderText>("Lines", 2);

    public static readonly HelpTopic Receipts = HelpTopic.Localized<SupplyOrderText>("Receipts", 2);

    public static readonly HelpTopic Create = HelpTopic.Localized<SupplyOrderText>("Create", 1);

    public static readonly HelpTopic Receive = HelpTopic.Localized<SupplyOrderText>("Receive", 2);

    public static readonly HelpTopic Partitions = HelpTopic.Localized<SupplyOrderText>("Partitions", 1);
}

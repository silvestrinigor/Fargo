using Fargo.Web.Common;
using Fargo.Web.Resources;

namespace Fargo.Web.Items;

/// <summary>
/// The explanations behind the information buttons of the Items page and its forms.
/// </summary>
/// <remarks>
/// The texts are the <c>Help_{Key}_*</c> entries of <c>Resources/ItemText.resx</c>, kept in line with
/// <c>docs/concepts/articles-and-items.md</c>.
/// </remarks>
public static class ItemHelp
{
    public static readonly HelpTopic Tree = HelpTopic.Localized<ItemText>("Tree", 2);

    public static readonly HelpTopic General = HelpTopic.Localized<ItemText>("General", 2);

    public static readonly HelpTopic Location = HelpTopic.Localized<ItemText>("Location", 1);

    public static readonly HelpTopic Move = HelpTopic.Localized<ItemText>("Move", 1);

    public static readonly HelpTopic Contents = HelpTopic.Localized<ItemText>("Contents", 2);

    public static readonly HelpTopic Partitions = HelpTopic.Localized<ItemText>("Partitions", 1);

    public static readonly HelpTopic History = HelpTopic.Localized<ItemText>("History", 1);

    public static readonly HelpTopic StockEvents = HelpTopic.Localized<ItemText>("StockEvents", 2);

    public static readonly HelpTopic Create = HelpTopic.Localized<ItemText>("Create", 2);

    public static readonly HelpTopic Assemble = HelpTopic.Localized<ItemText>("Assemble", 2);
}

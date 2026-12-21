using Fargo.Web.Common;
using Fargo.Web.Resources;

namespace Fargo.Web.Partitions;

/// <summary>
/// The explanations behind the information buttons of the Partitions page and the partition create form.
/// </summary>
/// <remarks>
/// The texts are the <c>Help_{Key}_*</c> entries of <c>Resources/PartitionText.resx</c>, kept in line with
/// <c>docs/concepts/partitions.md</c>.
/// </remarks>
public static class PartitionHelp
{
    public static readonly HelpTopic List = HelpTopic.Localized<PartitionText>("List", 2);

    public static readonly HelpTopic General = HelpTopic.Localized<PartitionText>("General", 1);

    public static readonly HelpTopic Hierarchy = HelpTopic.Localized<PartitionText>("Hierarchy", 2);

    public static readonly HelpTopic History = HelpTopic.Localized<PartitionText>("History", 1);

    public static readonly HelpTopic Parent = HelpTopic.Localized<PartitionText>("Parent", 1);

    public static readonly HelpTopic Create = HelpTopic.Localized<PartitionText>("Create", 1);

    public static readonly HelpTopic Entities = HelpTopic.Localized<PartitionText>("Entities", 2);

    public static readonly HelpTopic EntitiesGlobal = HelpTopic.Localized<PartitionText>("EntitiesGlobal", 3);
}

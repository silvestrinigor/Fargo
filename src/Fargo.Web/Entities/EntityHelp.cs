using Fargo.Web.Common;
using Fargo.Web.Resources;

namespace Fargo.Web.Entities;

/// <summary>
/// The explanations behind the information buttons of the Entities explorer.
/// </summary>
/// <remarks>
/// The texts are the <c>Help_{Key}_*</c> entries of <c>Resources/EntitiesText.resx</c>.
/// </remarks>
public static class EntityHelp
{
    public static readonly HelpTopic Filters = HelpTopic.Localized<EntitiesText>("Filters", 2);

    public static readonly HelpTopic Results = HelpTopic.Localized<EntitiesText>("Results", 2);
}

using Fargo.Web.Common;
using Fargo.Web.Resources;

namespace Fargo.Web.Account;

/// <summary>
/// The explanations behind the information buttons of the preferences page.
/// </summary>
/// <remarks>
/// The texts are the <c>Help_{Key}_*</c> entries of <c>Resources/PreferencesText.resx</c>.
/// </remarks>
public static class PreferencesHelp
{
    public static readonly HelpTopic Appearance = HelpTopic.Localized<PreferencesText>("Appearance", 2);

    public static readonly HelpTopic Language = HelpTopic.Localized<PreferencesText>("Language", 2);
}

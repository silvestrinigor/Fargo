using Fargo.Web.Common;
using Fargo.Web.Resources;

namespace Fargo.Web.ServiceAccounts;

/// <summary>
/// The explanations behind the information buttons of the Service accounts page and its forms.
/// </summary>
/// <remarks>
/// The texts are the <c>Help_{Key}_*</c> entries of <c>Resources/ServiceAccountText.resx</c>.
/// </remarks>
public static class ServiceAccountHelp
{
    public static readonly HelpTopic List = HelpTopic.Localized<ServiceAccountText>("List", 1);

    public static readonly HelpTopic General = HelpTopic.Localized<ServiceAccountText>("General", 2);

    public static readonly HelpTopic Permissions = HelpTopic.Localized<ServiceAccountText>("Permissions", 1);

    public static readonly HelpTopic Partitions = HelpTopic.Localized<ServiceAccountText>("Partitions", 1);

    public static readonly HelpTopic History = HelpTopic.Localized<ServiceAccountText>("History", 1);

    public static readonly HelpTopic Secret = HelpTopic.Localized<ServiceAccountText>("Secret", 1);

    public static readonly HelpTopic Create = HelpTopic.Localized<ServiceAccountText>("Create", 2);
}

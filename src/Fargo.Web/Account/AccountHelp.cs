using Fargo.Web.Common;
using Fargo.Web.Resources;

namespace Fargo.Web.Account;

/// <summary>
/// The explanations behind the information buttons of the account page.
/// </summary>
/// <remarks>
/// The texts are the <c>Help_{Key}_*</c> entries of <c>Resources/AccountText.resx</c>.
/// </remarks>
public static class AccountHelp
{
    public static readonly HelpTopic Profile = HelpTopic.Localized<AccountText>("Profile", 3);

    public static readonly HelpTopic Password = HelpTopic.Localized<AccountText>("Password", 2);
}

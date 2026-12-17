using Fargo.Web.Common;
using Fargo.Web.Resources;

namespace Fargo.Web.Chat;

/// <summary>
/// The explanation behind the assistant page's information button. The text is in <c>Resources/ChatText.resx</c>
/// (<c>Help_{Name}_Title</c>, <c>Help_{Name}_P{n}</c>).
/// </summary>
public static class ChatHelp
{
    public static readonly HelpTopic Assistant = HelpTopic.Localized<ChatText>("Assistant", 2);
}

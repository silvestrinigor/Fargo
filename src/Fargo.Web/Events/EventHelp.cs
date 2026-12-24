using Fargo.Web.Common;
using Fargo.Web.Resources;

namespace Fargo.Web.Events;

/// <summary>
/// The explanations behind the information buttons of the Events explorer. The texts are the <c>Help_{Key}_*</c>
/// entries of <c>Resources/EventsText.resx</c>.
/// </summary>
public static class EventHelp
{
    public static readonly HelpTopic Filters = HelpTopic.Localized<EventsText>("Filters", 2);

    public static readonly HelpTopic Entity = HelpTopic.Localized<EventsText>("Entity", 2);

    public static readonly HelpTopic Results = HelpTopic.Localized<EventsText>("Results", 2);
}

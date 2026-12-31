using Fargo.Web.Common;
using Fargo.Web.Resources;

namespace Fargo.Web.Audit;

/// <summary>
/// The explanations behind the information buttons of the Audit explorer. The texts are the <c>Help_{Key}_*</c>
/// entries of <c>Resources/AuditText.resx</c>.
/// </summary>
public static class AuditHelp
{
    public static readonly HelpTopic Filters = HelpTopic.Localized<AuditText>("Filters", 2);

    public static readonly HelpTopic Results = HelpTopic.Localized<AuditText>("Results", 2);
}

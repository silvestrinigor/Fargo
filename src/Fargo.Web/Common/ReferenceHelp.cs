using Fargo.Web.Resources;
using Microsoft.Extensions.Localization;

namespace Fargo.Web.Common;

/// <summary>
/// The kinds of entity a reference can point to.
/// </summary>
public enum EntityKind
{
    Article,
    Partition,
    User,
    UserGroup,
    Item,
    ServiceAccount
}

/// <summary>
/// How a reference is worded and explained when the user cannot see the entity behind it. The text is in
/// <c>Resources/ReferenceText.resx</c>.
/// </summary>
public static class ReferenceHelp
{
    /// <summary>The text shown in place of the name for a reference that is not available.</summary>
    public static string Label(IStringLocalizer<ReferenceText> text, EntityKind kind, ReferenceState state) => state switch
    {
        ReferenceState.Loading => text["Reference_Loading"],
        ReferenceState.Restricted => text[$"Reference_Restricted_{kind}"],
        ReferenceState.NoPermission => text[$"Reference_Hidden_{kind}"],
        ReferenceState.Unavailable => text["Reference_Unavailable"],
        _ => string.Empty
    };

    public static HelpTopic? Topic(EntityKind kind, ReferenceState state) => state switch
    {
        ReferenceState.Restricted => HelpTopic.Localized<ReferenceText>($"Restricted_{kind}", 1),
        ReferenceState.NoPermission => HelpTopic.Localized<ReferenceText>($"Hidden_{kind}", 1),
        ReferenceState.Unavailable => HelpTopic.Localized<ReferenceText>("Unavailable", 1),
        _ => null
    };

    /// <summary>
    /// A summary such as "1 of 3 components is restricted", or <see langword="null"/> when all can be seen.
    /// </summary>
    /// <param name="key">The message key, for example <c>Summary_Components</c> ("Restricted components: {0} of {1}.").</param>
    public static string? RestrictedSummary(
        IStringLocalizer<ReferenceText> text, IReadOnlyCollection<ReferenceState> states, string key)
    {
        var hidden = states.Count(s => s is ReferenceState.Restricted or ReferenceState.NoPermission);

        return hidden == 0 ? null : text[key, hidden, states.Count].Value;
    }
}

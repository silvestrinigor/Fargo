using Fargo.Web.Resources;
using Microsoft.Extensions.Localization;

namespace Fargo.Web.Articles;

/// <summary>
/// Display text for the numeric enums of the article contract, from <c>Resources/ArticleText.resx</c>.
/// </summary>
public static class ArticleLabels
{
    public static string Type(IStringLocalizer<ArticleText> text, int? value) => value switch
    {
        1 => text["ArticleType_Default"],
        2 => text["ArticleType_Variation"],
        3 => text["ArticleType_Pack"],
        4 => text["ArticleType_Kit"],
        5 => text["ArticleType_Container"],
        _ => text["ArticleType_Unknown"]
    };

    /// <summary>The type as it reads inside a sentence, such as "New kit article".</summary>
    public static string NewTitle(IStringLocalizer<ArticleText> text, int? value) => value switch
    {
        2 => text["Create_Title_Variation"],
        3 => text["Create_Title_Pack"],
        4 => text["Create_Title_Kit"],
        5 => text["Create_Title_Container"],
        _ => text["Create_Title_Default"]
    };

    public static string Tracking(IStringLocalizer<ArticleText> text, int? value) => value switch
    {
        1 => text["Tracking_Entity"],
        2 => text["Tracking_Event"],
        _ => text["Tracking_Unknown"]
    };

    /// <summary>The article event types, from <c>Fargo.Core.Events.ArticleEventType</c>.</summary>
    public static string EventType(IStringLocalizer<ArticleText> text, int value) => value switch
    {
        1 => text["Event_Created"],
        2 => text["Event_Edited"],
        3 => text["Event_Activated"],
        4 => text["Event_Deactivated"],
        5 => text["Event_PartitionsChanged"],
        _ => text["Event_Unknown"]
    };
}

namespace Fargo.Web.Articles;

/// <summary>
/// Display text for the numeric enums of the article contract.
/// </summary>
public static class ArticleLabels
{
    public static string Type(int? value) => value switch
    {
        1 => "Default",
        2 => "Variation",
        3 => "Pack",
        4 => "Kit",
        5 => "Container",
        _ => "Unknown"
    };

    public static string Tracking(int? value) => value switch
    {
        1 => "Entity",
        2 => "Event",
        _ => "Unknown"
    };
}
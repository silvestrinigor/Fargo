namespace Fargo.Web.Articles;

/// <summary>
/// The topics an article is shown and edited in. Stock has no edit topic: it changes through stock operations.
/// </summary>
public static class ArticleTabs
{
    public const string General = "general";

    public const string Partitions = "partitions";

    public const string Physical = "physical";

    public const string Stock = "stock";

    public const string History = "history";

    /// <summary>
    /// The edit topic that matches a view topic. Stock and History have no edit form, so they fall back to General.
    /// </summary>
    public static string ForEdit(string tab) => tab is Stock or History ? General : tab;
}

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

    /// <summary>
    /// The edit topic that matches a view topic.
    /// </summary>
    public static string ForEdit(string tab) => tab == Stock ? General : tab;
}
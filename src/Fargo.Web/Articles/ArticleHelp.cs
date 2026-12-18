using Fargo.Web.Common;
using Fargo.Web.Resources;

namespace Fargo.Web.Articles;

/// <summary>
/// The explanations behind the information buttons of the Articles page. The view and the edit form share them; the
/// text is in <c>Resources/ArticleText.resx</c> (<c>Help_{Name}_Title</c>, <c>Help_{Name}_P{n}</c>).
/// </summary>
/// <remarks>
/// Kept in line with <c>docs/concepts/articles-and-items.md</c> and <c>docs/concepts/partitions.md</c>.
/// </remarks>
public static class ArticleHelp
{
    public static readonly HelpTopic List = HelpTopic.Localized<ArticleText>("List", 2);

    public static readonly HelpTopic General = HelpTopic.Localized<ArticleText>("General", 3);

    public static readonly HelpTopic Create = HelpTopic.Localized<ArticleText>("Create", 2);

    public static readonly HelpTopic Types = HelpTopic.Localized<ArticleText>("Types", 2);

    public static readonly HelpTopic Tracking = HelpTopic.Localized<ArticleText>("Tracking", 2);

    public static readonly HelpTopic Color = HelpTopic.Localized<ArticleText>("Color", 1);

    public static readonly HelpTopic PartitionsCreate = HelpTopic.Localized<ArticleText>("PartitionsCreate", 1);

    public static readonly HelpTopic Composition = HelpTopic.Localized<ArticleText>("Composition", 1);

    public static readonly HelpTopic Partitions = HelpTopic.Localized<ArticleText>("Partitions", 1);

    public static readonly HelpTopic PartitionsEdit = HelpTopic.Localized<ArticleText>("PartitionsEdit", 1);

    public static readonly HelpTopic Physical = HelpTopic.Localized<ArticleText>("Physical", 2);

    public static readonly HelpTopic Stock = HelpTopic.Localized<ArticleText>("Stock", 2);

    public static readonly HelpTopic History = HelpTopic.Localized<ArticleText>("History", 1);
}

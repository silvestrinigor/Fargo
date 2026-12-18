namespace Fargo.Web.Common;

/// <summary>
/// A short explanation of a part of the page, opened from its information button.
/// </summary>
/// <remarks>
/// A localized topic reads its title and paragraphs from a resource file: <c>Help_{Key}_Title</c> and
/// <c>Help_{Key}_P1</c> to <c>Help_{Key}_P{n}</c> in the resource of <see cref="Resource"/>. A topic built from
/// literal text (<see cref="Title"/>, <see cref="Paragraphs"/>) is shown as is; new topics should be localized.
/// </remarks>
public sealed record HelpTopic(string Title, IReadOnlyList<string> Paragraphs)
{
    /// <summary>The resource marker type (for example <c>ArticleText</c>), for a localized topic.</summary>
    public Type? Resource { get; init; }

    public string? Key { get; init; }

    public int ParagraphCount { get; init; }

    public static HelpTopic Localized<TResource>(string key, int paragraphs)
        => new(key, []) { Resource = typeof(TResource), Key = key, ParagraphCount = paragraphs };
}

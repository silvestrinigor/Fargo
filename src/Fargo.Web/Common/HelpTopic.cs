namespace Fargo.Web.Common;

/// <summary>
/// A short explanation of a part of the page, opened from its information button.
/// </summary>
public sealed record HelpTopic(string Title, IReadOnlyList<string> Paragraphs);
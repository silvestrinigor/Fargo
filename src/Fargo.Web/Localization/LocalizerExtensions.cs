using Microsoft.Extensions.Localization;

namespace Fargo.Web.Localization;

public static class LocalizerExtensions
{
    /// <summary>
    /// The message for a count, from the keys <c>{key}_One</c> and <c>{key}_Other</c>, with the count as <c>{0}</c>
    /// and <paramref name="arguments"/> after it.
    /// </summary>
    /// <remarks>
    /// Two forms are enough for English and the languages planned so far; a language with more plural forms would
    /// move this to ICU messages without changing its callers.
    /// </remarks>
    public static string Plural(this IStringLocalizer localizer, int count, string key, params object[] arguments)
        => localizer[$"{key}_{(count == 1 ? "One" : "Other")}", [count, .. arguments]];
}

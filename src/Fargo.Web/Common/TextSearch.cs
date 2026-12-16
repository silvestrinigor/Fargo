using System.Globalization;

namespace Fargo.Web.Common;

/// <summary>
/// The search the trees run in the browser: a part of the text, ignoring case and accents in the current culture.
/// </summary>
public static class TextSearch
{
    public static bool Contains(string? value, string? search)
        => !string.IsNullOrWhiteSpace(search)
            && value is not null
            && CultureInfo.CurrentCulture.CompareInfo.IndexOf(
                value, search.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}

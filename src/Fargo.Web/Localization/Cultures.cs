using System.Globalization;

namespace Fargo.Web.Localization;

/// <summary>
/// The languages Fargo.Web is shown in.
/// </summary>
/// <remarks>
/// English is the default and today the only shipped language. Adding one is adding its culture here and its
/// <c>Resources/*.{culture}.resx</c> files; no screen changes. The pseudo-language exists only in Development, to
/// find text that was not moved to resources and layouts that break with longer text.
/// </remarks>
public static class Cultures
{
    public const string Default = "en";

    /// <summary>A generated pseudo-translation: accented, about 40% longer, in brackets.</summary>
    public const string Pseudo = "qps-Ploc";

    public static readonly IReadOnlyList<string> Shipped = [Default];

    public static IReadOnlyList<string> Supported(bool development)
        => development ? [.. Shipped, Pseudo] : Shipped;

    public static bool IsPseudo(CultureInfo culture) => string.Equals(culture.Name, Pseudo, StringComparison.OrdinalIgnoreCase);
}

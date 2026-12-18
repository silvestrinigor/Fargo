using Microsoft.Extensions.Localization;
using System.Globalization;
using System.Text;

namespace Fargo.Web.Localization;

/// <summary>
/// Turns English text into a pseudo-translation when the current UI culture is <see cref="Cultures.Pseudo"/>, so text
/// that bypasses the resources stands out as plain English. Placeholders such as <c>{0}</c> are kept.
/// </summary>
public static class PseudoLocalization
{
    private const string From = "abcdeghiklnoprstuwyzABCDEGHIKLNOPRSTUWYZ";
    private const string To = "àƀçđéĝĥîķļñöþŕšţûŵýžÀƁÇĐÉĜĤÎĶĻÑÖÞŔŠŢÛŴÝŽ";

    public static string Apply(string value)
    {
        if (!Cultures.IsPseudo(CultureInfo.CurrentUICulture) || string.IsNullOrEmpty(value))
        {
            return value;
        }

        var builder = new StringBuilder("[", value.Length * 2);
        var inPlaceholder = false;

        foreach (var c in value)
        {
            if (c == '{')
            {
                inPlaceholder = true;
            }

            var index = inPlaceholder ? -1 : From.IndexOf(c);

            builder.Append(index >= 0 ? To[index] : c);

            if (c == '}')
            {
                inPlaceholder = false;
            }
        }

        // About 40% longer, as some languages are.
        builder.Append(' ').Append('~', Math.Max(2, value.Length * 2 / 5)).Append(']');

        return builder.ToString();
    }
}

/// <summary>
/// Wraps the resource localizers so their text goes through <see cref="PseudoLocalization"/>. Registered only in
/// Development.
/// </summary>
public sealed class PseudoStringLocalizerFactory(IStringLocalizerFactory inner) : IStringLocalizerFactory
{
    public IStringLocalizer Create(Type resourceSource) => new PseudoStringLocalizer(inner.Create(resourceSource));

    public IStringLocalizer Create(string baseName, string location) => new PseudoStringLocalizer(inner.Create(baseName, location));

    private sealed class PseudoStringLocalizer(IStringLocalizer inner) : IStringLocalizer
    {
        public LocalizedString this[string name] => Wrap(inner[name]);

        public LocalizedString this[string name, params object[] arguments]
        {
            get
            {
                var format = Wrap(inner[name]);

                return new LocalizedString(name, string.Format(CultureInfo.CurrentCulture, format.Value, arguments), format.ResourceNotFound);
            }
        }

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
            => inner.GetAllStrings(includeParentCultures).Select(Wrap);

        private static LocalizedString Wrap(LocalizedString value)
            => new(value.Name, PseudoLocalization.Apply(value.Value), value.ResourceNotFound, value.SearchedLocation);
    }
}

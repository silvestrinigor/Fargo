using System.Globalization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fargo.Web.Tests;

/// <summary>
/// Localizers over the real <c>.resx</c> files of Fargo.Web, in English.
/// </summary>
internal static class Localizers
{
    private static readonly ResourceManagerStringLocalizerFactory Factory = new(
        Options.Create(new LocalizationOptions()), NullLoggerFactory.Instance);

    public static IStringLocalizer<T> For<T>()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");

        return new StringLocalizer<T>(Factory);
    }
}
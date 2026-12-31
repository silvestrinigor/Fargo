using Fargo.Core.Common;
using Fargo.Web.Localization;
using Fargo.Web.Resources;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Fargo.Web.Tests;

/// <summary>
/// Checks the <c>.resx</c> files of Fargo.Web: every entry has text, every culture keeps the placeholders of the
/// neutral file, and every API error code has a message.
/// </summary>
public partial class ResourceTests
{
    [GeneratedRegex(@"\{(\w+)(?::[^}]*)?\}")]
    private static partial Regex Placeholder();

    public static TheoryData<string> Files => [.. NeutralFiles().Select(Path.GetFileName).OfType<string>()];

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryEntry_ShouldHaveText(string file)
    {
        var empty = Entries(Path.Combine(ResourcesDirectory(), file)).Where(e => string.IsNullOrWhiteSpace(e.Value)).Select(e => e.Key);

        Assert.Empty(empty);
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryCulture_ShouldKeepTheKeysAndPlaceholdersOfTheNeutralFile(string file)
    {
        var neutral = Entries(Path.Combine(ResourcesDirectory(), file));
        var name = Path.GetFileNameWithoutExtension(file);

        foreach (var culture in Directory.GetFiles(ResourcesDirectory(), $"{name}.*.resx"))
        {
            var translated = Entries(culture);

            foreach (var (key, value) in translated)
            {
                Assert.True(neutral.ContainsKey(key), $"{Path.GetFileName(culture)} has '{key}', which {file} has not.");
                Assert.Equal(Placeholders(neutral[key]), Placeholders(value));
            }
        }
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryShippedCulture_ShouldTranslateEveryNeutralKey(string file)
    {
        var neutral = Entries(Path.Combine(ResourcesDirectory(), file));
        var name = Path.GetFileNameWithoutExtension(file);

        foreach (var culture in Cultures.Shipped.Where(c => !string.Equals(c, Cultures.Default, StringComparison.OrdinalIgnoreCase)))
        {
            var path = Path.Combine(ResourcesDirectory(), $"{name}.{culture}.resx");
            Assert.True(File.Exists(path), $"Shipped culture '{culture}' has no {name}.{culture}.resx.");

            var translated = Entries(path);
            var missing = neutral.Keys
                .Where(key => !translated.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
                .Select(key => $"{name}.{culture}: {key}");

            Assert.Empty(missing);
        }
    }

    [Fact]
    public void EveryApiErrorCode_ShouldHaveAMessage()
    {
        var keys = Entries(Path.Combine(ResourcesDirectory(), "ApiErrorText.resx"));

        var missing = FargoErrorCodes.All.Select(c => c.Code).Where(c => !keys.ContainsKey($"ApiError_{c.Replace('.', '_')}"));

        Assert.Empty(missing);
    }

    [Fact]
    public void EveryAuditLogType_ShouldHaveACommandLabel()
    {
        var keys = Entries(Path.Combine(ResourcesDirectory(), "AuditText.resx"));

        var missing = Enum.GetNames<Fargo.Core.Audits.AuditLogType>().Where(name => !keys.ContainsKey($"Command_{name}"));

        Assert.Empty(missing);
    }

    [Fact]
    public void EveryResourceMarker_ShouldResolveFromTheAssembly()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");

        Assert.False(Localizers.For<ArticleText>()["ArticleType_Kit"].ResourceNotFound);
        Assert.False(Localizers.For<CommonText>()["Action_Edit"].ResourceNotFound);
        Assert.False(Localizers.For<ApiErrorText>()["Generic"].ResourceNotFound);
        Assert.False(Localizers.For<ReferenceText>()["Reference_Unavailable"].ResourceNotFound);
        Assert.False(Localizers.For<SystemText>()["Page_Title"].ResourceNotFound);
        Assert.False(string.IsNullOrEmpty(ValidationText.NameRequired));
    }

    private static IEnumerable<string> NeutralFiles()
        => Directory.GetFiles(ResourcesDirectory(), "*.resx").Where(f => Path.GetFileNameWithoutExtension(f).IndexOf('.') < 0);

    private static string[] Placeholders(string text)
        => [.. Placeholder().Matches(text).Select(m => m.Groups[1].Value).Order()];

    private static Dictionary<string, string> Entries(string path)
        => XDocument.Load(path).Root!.Elements("data")
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value") ?? string.Empty);

    private static string ResourcesDirectory() => Path.Combine(AppContext.BaseDirectory, "Resources");
}

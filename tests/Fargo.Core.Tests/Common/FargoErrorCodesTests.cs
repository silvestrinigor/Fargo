using Fargo.Core.Common;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Fargo.Core.Tests.Common;

public partial class FargoErrorCodesTests
{
    private static readonly IReadOnlyList<string> Constants = typeof(FargoErrorCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.IsLiteral && f.FieldType == typeof(string))
        .Select(f => (string)f.GetRawConstantValue()!)
        .ToList();

    [GeneratedRegex(@"^[A-Z][A-Za-z]+\.[A-Z][A-Za-z]+$")]
    private static partial Regex CodePattern();

    [Fact]
    public void EveryCode_ShouldBeListedOnceInAll()
    {
        var listed = FargoErrorCodes.All.Select(c => c.Code).ToList();

        Assert.Equal(listed.Count, listed.Distinct().Count());
        Assert.Equal(Constants.Order(), listed.Order());
    }

    [Fact]
    public void EveryCode_ShouldBeNamedAreaDotProblem()
        => Assert.All(Constants, code => Assert.Matches(CodePattern(), code));

    [Fact]
    public void EveryCode_ShouldHaveADescription()
        => Assert.All(FargoErrorCodes.All, c => Assert.False(string.IsNullOrWhiteSpace(c.Description)));

    [Fact]
    public void EveryErrorType_ShouldHaveAGenericCodeInTheCatalog()
    {
        foreach (var type in Enum.GetValues<FargoErrorType>())
        {
            Assert.Contains(FargoErrorCodes.ForErrorType(type), Constants);
        }
    }

    [Fact]
    public void EveryCode_ShouldBeDocumented_AndTheDocsShouldListNoOther()
    {
        var doc = File.ReadAllText(Path.Combine(RepositoryRoot(), "docs", "web-api", "error-codes.md"));

        var documented = Regex.Matches(doc, @"^\| `([A-Za-z]+\.[A-Za-z]+)` \|", RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value)
            .ToHashSet();

        Assert.Empty(Constants.Except(documented));
        Assert.Empty(documented.Except(Constants));
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "docs")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("The repository root was not found.");
    }
}

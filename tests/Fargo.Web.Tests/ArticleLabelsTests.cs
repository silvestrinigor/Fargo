using Fargo.Web.Articles;

namespace Fargo.Web.Tests;

public class ArticleLabelsTests
{
    [Theory]
    [InlineData(1, "Default")]
    [InlineData(2, "Variation")]
    [InlineData(3, "Pack")]
    [InlineData(4, "Kit")]
    [InlineData(5, "Container")]
    [InlineData(99, "Unknown")]
    [InlineData(null, "Unknown")]
    public void Type_ShouldMapEveryKnownValueAndNotThrowOnUnknownOnes(int? value, string expected)
        => Assert.Equal(expected, ArticleLabels.Type(value));

    [Theory]
    [InlineData(1, "Entity")]
    [InlineData(2, "Event")]
    [InlineData(0, "Unknown")]
    [InlineData(null, "Unknown")]
    public void Tracking_ShouldMapEveryKnownValueAndNotThrowOnUnknownOnes(int? value, string expected)
        => Assert.Equal(expected, ArticleLabels.Tracking(value));
}
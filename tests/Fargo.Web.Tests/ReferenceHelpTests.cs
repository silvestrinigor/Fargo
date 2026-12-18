using Fargo.Web.Common;
using Fargo.Web.Resources;

namespace Fargo.Web.Tests;

public class ReferenceHelpTests
{
    private readonly Microsoft.Extensions.Localization.IStringLocalizer<ReferenceText> text = Localizers.For<ReferenceText>();

    [Fact]
    public void Label_ShouldNameTheKindAndNeverShowAnIdentifier()
    {
        Assert.Equal("Restricted article", ReferenceHelp.Label(text, EntityKind.Article, ReferenceState.Restricted));
        Assert.Equal("Restricted partition", ReferenceHelp.Label(text, EntityKind.Partition, ReferenceState.Restricted));
        Assert.Equal("Hidden partition", ReferenceHelp.Label(text, EntityKind.Partition, ReferenceState.NoPermission));
        Assert.Equal("Name unavailable", ReferenceHelp.Label(text, EntityKind.Article, ReferenceState.Unavailable));
    }

    [Fact]
    public void Topic_ShouldExplainEveryStateTheUserCannotSee()
    {
        Assert.NotNull(ReferenceHelp.Topic(EntityKind.Article, ReferenceState.Restricted));
        Assert.NotNull(ReferenceHelp.Topic(EntityKind.Partition, ReferenceState.NoPermission));
        Assert.NotNull(ReferenceHelp.Topic(EntityKind.Article, ReferenceState.Unavailable));
        Assert.Null(ReferenceHelp.Topic(EntityKind.Article, ReferenceState.Available));
    }

    [Fact]
    public void RestrictedSummary_ShouldCountTheReferencesTheUserCannotSee()
    {
        Assert.Null(ReferenceHelp.RestrictedSummary(
            text, [ReferenceState.Available, ReferenceState.Available], "Summary_Components"));
        Assert.Equal("Restricted components: 1 of 3.", ReferenceHelp.RestrictedSummary(
            text, [ReferenceState.Available, ReferenceState.Restricted, ReferenceState.Available], "Summary_Components"));
        Assert.Equal("Restricted components: 2 of 2.", ReferenceHelp.RestrictedSummary(
            text, [ReferenceState.Restricted, ReferenceState.NoPermission], "Summary_Components"));
    }
}

using Fargo.Web.Articles;

namespace Fargo.Web.Tests;

public class ArticleCreateStepsTests
{
    [Fact]
    public void EveryType_ShouldStartWithTheTypeAndEndWithThePartitions()
    {
        foreach (var type in new[] { 1, 2, 3, 4, 5 })
        {
            var steps = ArticleCreateSteps.For(type);

            Assert.Equal(ArticleCreateStep.Type, steps[0]);
            Assert.Equal(ArticleCreateStep.Partitions, steps[^1]);
        }
    }

    [Fact]
    public void EachType_ShouldHaveTheStepsOfWhatItIsBuiltFrom()
    {
        Assert.Equal([ArticleCreateStep.Type, ArticleCreateStep.Details, ArticleCreateStep.Partitions], ArticleCreateSteps.For(ArticleCreateModel.DefaultType));
        Assert.Contains(ArticleCreateStep.Source, ArticleCreateSteps.For(ArticleCreateModel.VariationType));
        Assert.Contains(ArticleCreateStep.Source, ArticleCreateSteps.For(ArticleCreateModel.PackType));
        Assert.Contains(ArticleCreateStep.Components, ArticleCreateSteps.For(ArticleCreateModel.KitType));
        Assert.Contains(ArticleCreateStep.Capacity, ArticleCreateSteps.For(ArticleCreateModel.ContainerType));
        Assert.Contains(ArticleCreateStep.Allowed, ArticleCreateSteps.For(ArticleCreateModel.ContainerType));
    }

    [Fact]
    public void TheSourceStep_ShouldComeBeforeTheDetails()
    {
        var steps = ArticleCreateSteps.For(ArticleCreateModel.VariationType).ToList();

        Assert.True(steps.IndexOf(ArticleCreateStep.Source) < steps.IndexOf(ArticleCreateStep.Details));
    }

    [Fact]
    public void EveryValidatedField_ShouldBelongToAStep()
    {
        var all = Enum.GetValues<ArticleCreateStep>().SelectMany(ArticleCreateSteps.Fields).ToHashSet();

        foreach (var field in new[] { "Name", "ExternalId", "TrackingMode", "Source", "PackQuantity", "KitComponents", "MaxMass", "MaxVolume", "AllowedArticles" })
        {
            Assert.Contains(field, all);
        }
    }

    [Fact]
    public void TheSourceTitle_ShouldFollowTheType()
    {
        Assert.Equal("Step_SourcePack", ArticleCreateSteps.TitleKey(ArticleCreateStep.Source, ArticleCreateModel.PackType));
        Assert.Equal("Step_SourceVariation", ArticleCreateSteps.TitleKey(ArticleCreateStep.Source, ArticleCreateModel.VariationType));
    }
}

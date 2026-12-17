using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Informations;
using UnitsNet;

namespace Fargo.Core.Tests.Articles;

public class ArticleTrackingModeTests
{
    private static readonly Name Aname = new("Widget");

    private static Article Source(ArticleTrackingMode mode)
        => Article.NewArticle(new Name("Source"), mode);

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(255)]
    public void NewArticle_UndefinedTrackingMode_Throws(byte value)
    {
        var ex = Assert.ThrowsAny<FargoCoreException>(() => Article.NewArticle(Aname, (ArticleTrackingMode)value));

        Assert.Equal(FargoErrorType.InvalidOperation, ex.ErrorType);
    }

    [Theory]
    [InlineData(ArticleTrackingMode.Entity)]
    [InlineData(ArticleTrackingMode.Event)]
    public void NewArticleVariation_TakesTheSourceTrackingMode(ArticleTrackingMode mode)
    {
        var variation = Article.NewArticleVariation(Aname, Source(mode));

        Assert.Equal(mode, variation.TrackingMode);
    }

    [Theory]
    [InlineData(ArticleTrackingMode.Entity)]
    [InlineData(ArticleTrackingMode.Event)]
    public void NewArticlePack_TakesTheSourceTrackingMode(ArticleTrackingMode mode)
    {
        var pack = Article.NewArticlePack(Aname, Source(mode), Scalar.FromAmount(6));

        Assert.Equal(mode, pack.TrackingMode);
    }

    [Fact]
    public void NewArticlePack_EntityPackOfEventSource_IsAllowed()
    {
        var pack = Article.NewArticlePack(Aname, Source(ArticleTrackingMode.Event), Scalar.FromAmount(10000), ArticleTrackingMode.Entity);

        Assert.Equal(ArticleTrackingMode.Entity, pack.TrackingMode);
        Assert.Equal(ArticleTrackingMode.Event, pack.Pack!.FromArticle.TrackingMode);
    }

    [Fact]
    public void NewArticlePack_EventPackOfEntitySource_Throws()
    {
        var exception = Assert.ThrowsAny<FargoCoreException>(() => Article.NewArticlePack(
            Aname, Source(ArticleTrackingMode.Entity), Scalar.FromAmount(6), ArticleTrackingMode.Event));

        Assert.Equal(FargoErrorCodes.ArticlePackTrackingModeNotAllowed, exception.Code);
        Assert.Equal(FargoErrorType.InvalidOperation, exception.ErrorType);
    }

    [Theory]
    [InlineData(ArticleTrackingMode.Entity)]
    [InlineData(ArticleTrackingMode.Event)]
    public void NewArticlePack_WithExplicitSameModeAsSource_IsAllowed(ArticleTrackingMode mode)
    {
        var pack = Article.NewArticlePack(Aname, Source(mode), Scalar.FromAmount(6), mode);

        Assert.Equal(mode, pack.TrackingMode);
    }

    [Theory]
    [InlineData(ArticleTrackingMode.Entity)]
    [InlineData(ArticleTrackingMode.Event)]
    public void NewArticleKit_TakesTheComponentsTrackingMode(ArticleTrackingMode mode)
    {
        var c1 = Article.NewArticle(new Name("C1"), mode);
        var c2 = Article.NewArticle(new Name("C2"), mode);

        var kit = Article.NewArticleKit(Aname, [(c1, Scalar.FromAmount(1)), (c2, Scalar.FromAmount(2))]);

        Assert.Equal(mode, kit.TrackingMode);
    }

    [Fact]
    public void NewArticleKit_WhenComponentsHaveDifferentTrackingModes_Throws()
    {
        var entity = Article.NewArticle(new Name("Entity"), ArticleTrackingMode.Entity);
        var @event = Article.NewArticle(new Name("Event"), ArticleTrackingMode.Event);

        var exception = Assert.ThrowsAny<FargoCoreException>(() => Article.NewArticleKit(
            Aname,
            [(entity, Scalar.FromAmount(1)), (@event, Scalar.FromAmount(1))]));

        Assert.Equal(FargoErrorType.InvalidOperation, exception.ErrorType);
    }

    [Fact]
    public void NewArticleKit_WithoutComponents_Throws()
        => Assert.ThrowsAny<FargoCoreException>(() => Article.NewArticleKit(Aname, []));
}

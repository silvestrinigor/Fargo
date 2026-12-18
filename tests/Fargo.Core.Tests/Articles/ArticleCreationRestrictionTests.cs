using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Informations;
using UnitsNet;

namespace Fargo.Core.Tests.Articles;

public class ArticleCreationRestrictionTests
{
    private static Article Entity(string name = "Bolt") => Article.NewArticle(new Name(name), ArticleTrackingMode.Entity);

    private static Article Event(string name = "Sand") => Article.NewArticle(new Name(name), ArticleTrackingMode.Event);

    [Fact]
    public void NewArticleVariation_OfAContainer_ShouldThrow()
    {
        var pallet = Article.NewArticleContainer(new Name("Pallet"));

        var exception = Assert.Throws<FargoCoreException>(() => Article.NewArticleVariation(new Name("Blue pallet"), pallet));

        Assert.Equal(FargoErrorCodes.ArticleVariationOfContainerNotAllowed, exception.Code);
    }

    [Fact]
    public void NewArticleVariation_OfADefaultArticle_ShouldWork()
    {
        var variation = Article.NewArticleVariation(new Name("Blue bolt"), Entity());

        Assert.Equal(ArticleType.Variation, variation.ArticleType);
    }

    [Fact]
    public void NewArticlePack_OfAContainer_ShouldWork()
    {
        var tote = Article.NewArticleContainer(new Name("Tote"));

        var pack = Article.NewArticlePack(new Name("10 totes"), tote, Scalar.FromAmount(10));

        Assert.Equal(ArticleType.Pack, pack.ArticleType);
    }

    [Fact]
    public void NewArticleKit_WithAContainerComponent_ShouldWork()
    {
        var box = Article.NewArticleContainer(new Name("Box"));

        var kit = Article.NewArticleKit(new Name("Shipping kit"), [(box, Scalar.FromAmount(1)), (Entity("Tape"), Scalar.FromAmount(2))]);

        Assert.Equal(2, kit.KitComponents.Count);
    }

    [Fact]
    public void NewArticleKit_WithTheSameArticleTwice_ShouldThrow()
    {
        var bolt = Entity();

        var exception = Assert.Throws<FargoCoreException>(
            () => Article.NewArticleKit(new Name("Kit"), [(bolt, Scalar.FromAmount(2)), (bolt, Scalar.FromAmount(1))]));

        Assert.Equal(FargoErrorCodes.ArticleKitComponentRepeated, exception.Code);
    }

    [Fact]
    public void NewArticleKit_WithAFractionalEntityQuantity_ShouldThrow()
    {
        var exception = Assert.Throws<FargoCoreException>(
            () => Article.NewArticleKit(new Name("Kit"), [(Entity(), Scalar.FromAmount(2.5))]));

        Assert.Equal(FargoErrorCodes.ArticleComponentQuantityNotWhole, exception.Code);
    }

    [Fact]
    public void NewArticleKit_WithAFractionalEventQuantity_ShouldWork()
    {
        var kit = Article.NewArticleKit(new Name("Mix"), [(Event(), Scalar.FromAmount(2.5)), (Event("Gravel"), Scalar.FromAmount(1))]);

        Assert.Equal(2, kit.KitComponents.Count);
    }

    [Fact]
    public void NewArticlePack_WithAFractionalEntityQuantity_ShouldThrow()
    {
        var exception = Assert.Throws<FargoCoreException>(
            () => Article.NewArticlePack(new Name("Pack"), Entity(), Scalar.FromAmount(1.5)));

        Assert.Equal(FargoErrorCodes.ArticleComponentQuantityNotWhole, exception.Code);
    }

    [Fact]
    public void NewArticlePack_EntityPackOfAnEventSource_AllowsAFractionalQuantity()
    {
        // The pack is entity-tracked, but its quantity counts the event-tracked source, which can be fractional.
        var pack = Article.NewArticlePack(new Name("Sack"), Event(), Scalar.FromAmount(2.5), ArticleTrackingMode.Entity);

        Assert.Equal(ArticleTrackingMode.Entity, pack.TrackingMode);
    }
}

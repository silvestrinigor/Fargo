using Fargo.Web.Articles;
using Fargo.Web.Authentication;
using Fargo.Web.Items;
using System.ComponentModel.DataAnnotations;

namespace Fargo.Web.Tests;

public class StockEventRecordTests
{
    private static ArticlePick EventArticle() => new(Guid.NewGuid(), "Sugar", ArticleCreateModel.DefaultType, ArticleCreateModel.EventTracking);

    private static ArticlePick EntityArticle() => new(Guid.NewGuid(), "Pallet", ArticleCreateModel.DefaultType, ArticleCreateModel.EntityTracking);

    private static ContainerChoice SomeContainer() => new(Guid.NewGuid(), "Shelf A");

    private static List<ValidationResult> Validate(StockEventRecord model)
        => model.Validate(new ValidationContext(model)).ToList();

    [Fact]
    public void AValidAddHasNoErrors()
    {
        var model = new StockEventRecord { Kind = StockEventKind.Add, Container = SomeContainer(), Article = EventArticle(), Quantity = 5 };

        Assert.Empty(Validate(model));
    }

    [Fact]
    public void TheContainerIsRequired()
    {
        var model = new StockEventRecord { Container = null, Article = EventArticle(), Quantity = 1 };

        Assert.Contains(Validate(model), r => r.MemberNames.Contains(nameof(StockEventRecord.Container)));
    }

    [Fact]
    public void ArticleIsRequired()
    {
        var model = new StockEventRecord { Article = null, Quantity = 1 };

        Assert.Contains(Validate(model), r => r.MemberNames.Contains(nameof(StockEventRecord.Article)));
    }

    [Fact]
    public void TheArticleMustBeEventTracked()
    {
        var model = new StockEventRecord { Article = EntityArticle(), Quantity = 1 };

        Assert.Contains(Validate(model), r => r.MemberNames.Contains(nameof(StockEventRecord.Article)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void QuantityMustBePositive(double quantity)
    {
        var model = new StockEventRecord { Article = EventArticle(), Quantity = quantity };

        Assert.Contains(Validate(model), r => r.MemberNames.Contains(nameof(StockEventRecord.Quantity)));
    }

    [Fact]
    public void AMoveRequiresADestination()
    {
        var model = new StockEventRecord { Kind = StockEventKind.Move, Container = SomeContainer(), Article = EventArticle(), Quantity = 1, Destination = null };

        Assert.Contains(Validate(model), r => r.MemberNames.Contains(nameof(StockEventRecord.Destination)));
    }

    [Fact]
    public void AMoveRejectsTheSameSourceAndDestination()
    {
        var container = SomeContainer();
        var model = new StockEventRecord { Kind = StockEventKind.Move, Container = container, Article = EventArticle(), Quantity = 1, Destination = container };

        Assert.Contains(Validate(model), r => r.MemberNames.Contains(nameof(StockEventRecord.Destination)));
    }

    [Fact]
    public void ABackdatedEventRequiresADate()
    {
        var model = new StockEventRecord { Article = EventArticle(), Quantity = 1, OccurredNow = false, OccurredOn = null };

        Assert.Contains(Validate(model), r => r.MemberNames.Contains(nameof(StockEventRecord.OccurredOn)));
    }

    [Fact]
    public void PolicyMapsKindsToPermissions()
    {
        var creator = new UserAccess(new HashSet<int> { FargoPermissions.CreateItem }, new HashSet<Guid>());
        var loser = new UserAccess(new HashSet<int> { FargoPermissions.MarkItemLost }, new HashSet<Guid>());

        Assert.True(StockEventPolicy.CanRecord(creator, StockEventKind.Add));
        Assert.False(StockEventPolicy.CanRecord(creator, StockEventKind.Lost));
        Assert.True(StockEventPolicy.CanRecord(loser, StockEventKind.Found));
        Assert.False(StockEventPolicy.CanRecord(loser, StockEventKind.Add));

        Assert.Equal([StockEventKind.Add, StockEventKind.Remove, StockEventKind.Move], StockEventPolicy.Available(creator));
    }
}

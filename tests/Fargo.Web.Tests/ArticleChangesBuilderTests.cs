using Fargo.Web.Articles;

namespace Fargo.Web.Tests;

public class ArticleChangesBuilderTests
{
    private static readonly Guid PartitionA = Guid.NewGuid();
    private static readonly Guid PartitionB = Guid.NewGuid();

    private static ArticleEditModel Original() => new()
    {
        Name = "Bolt",
        Description = "Steel bolt",
        ExternalId = "123",
        Mass = "8 g",
        LengthX = "1 cm",
        LengthY = "1 cm",
        LengthZ = "3 cm",
        ShelfLifeDays = 30,
        UnitValueScore = 2,
        Partitions = [new(PartitionA, "A")]
    };

    [Fact]
    public void WithoutChanges_ShouldSendNothing()
    {
        var changes = ArticleChangesBuilder.Build(Original(), Original());

        Assert.False(changes.HasChanges);
        Assert.Null(changes.Fields);
    }

    [Fact]
    public void WhitespaceOnlyDifferences_ShouldNotCountAsChanges()
    {
        var edited = Original();
        edited.Name = "  Bolt ";
        edited.Mass = "8 g ";

        Assert.False(ArticleChangesBuilder.Build(Original(), edited).HasChanges);
    }

    [Fact]
    public void AChangedField_ShouldBeTheOnlyOneSent()
    {
        var edited = Original();
        edited.Name = "Hex bolt";

        var fields = ArticleChangesBuilder.Build(Original(), edited).Fields!;

        Assert.Equal("Hex bolt", fields.Name);
        Assert.Null(fields.Description);
        Assert.Null(fields.Mass);
        Assert.Null(fields.Dimension);
        Assert.Null(fields.ShelfLife);
        Assert.Null(fields.UnitValueScore);
        Assert.False(fields.RemoveMass);
    }

    [Fact]
    public void ClearedOptionalFields_ShouldSetTheirRemoveFlags()
    {
        var edited = Original();
        edited.ExternalId = "";
        edited.Mass = " ";
        edited.ShelfLifeDays = null;
        edited.UnitValueScore = null;

        var fields = ArticleChangesBuilder.Build(Original(), edited).Fields!;

        Assert.True(fields.RemoveExternalId);
        Assert.True(fields.RemoveMass);
        Assert.True(fields.RemoveShelfLife);
        Assert.True(fields.RemoveUnitValueScore);
        Assert.Null(fields.Mass);
    }

    [Fact]
    public void AClearedDescription_ShouldBeSentAsEmptyText()
    {
        var edited = Original();
        edited.Description = null;

        Assert.Equal(string.Empty, ArticleChangesBuilder.Build(Original(), edited).Fields!.Description);
    }

    [Fact]
    public void DimensionAxes_ShouldBeIndependent()
    {
        var edited = Original();
        edited.LengthX = "2 cm";
        edited.LengthZ = null;

        var dimension = ArticleChangesBuilder.Build(Original(), edited).Fields!.Dimension!;

        Assert.Equal("2 cm", dimension.LengthX);
        Assert.Null(dimension.LengthY);
        Assert.False(dimension.RemoveLengthY);
        Assert.True(dimension.RemoveLengthZ);
    }

    [Fact]
    public void ShelfLife_ShouldBeSentInTheApiFormat()
    {
        var edited = Original();
        edited.ShelfLifeDays = 730;

        Assert.Equal("730.00:00:00", ArticleChangesBuilder.Build(Original(), edited).Fields!.ShelfLife);
    }

    [Fact]
    public void Partitions_ShouldBeSplitIntoAddedAndRemoved()
    {
        var edited = Original();
        edited.Partitions = [new(PartitionB, "B")];

        var changes = ArticleChangesBuilder.Build(Original(), edited);

        Assert.Equal([PartitionB], changes.PartitionsToAdd);
        Assert.Equal([PartitionA], changes.PartitionsToRemove);
        Assert.Null(changes.Fields);
    }

    [Fact]
    public void WithSaved_ShouldTakeTheEditedValuesOfTheSavedPartsOnly()
    {
        var edited = Original();
        edited.Name = "Hex bolt";
        edited.Partitions = [new(PartitionB, "B")];

        var next = ArticleEditModel.WithSaved(Original(), edited, [ArticleSavePart.Fields]);
        var remaining = ArticleChangesBuilder.Build(next, edited);

        Assert.Null(remaining.Fields);
        Assert.True(remaining.HasPartitionChanges);
    }

    [Fact]
    public void ATopic_ShouldSendOnlyItsOwnChangesInOneRequest()
    {
        var edited = Original();
        edited.Name = "Hex bolt";
        edited.Mass = "9 g";
        edited.Partitions = [new(PartitionB, "B")];

        var general = ArticleChangesBuilder.Build(Original(), edited, ArticleTabs.General);
        var physical = ArticleChangesBuilder.Build(Original(), edited, ArticleTabs.Physical);
        var partitions = ArticleChangesBuilder.Build(Original(), edited, ArticleTabs.Partitions);

        Assert.Equal("Hex bolt", general.Fields!.Name);
        Assert.Null(general.Fields.Mass);
        Assert.False(general.HasPartitionChanges);

        Assert.Equal("9 g", physical.Fields!.Mass);
        Assert.Null(physical.Fields.Name);
        Assert.False(physical.HasPartitionChanges);

        Assert.Null(partitions.Fields);
        Assert.Equal([PartitionB], partitions.PartitionsToAdd);
    }

    [Fact]
    public void TheStockTopic_ShouldSendNothing()
    {
        var edited = Original();
        edited.Name = "Hex bolt";

        Assert.False(ArticleChangesBuilder.Build(Original(), edited, ArticleTabs.Stock).HasChanges);
    }

    [Fact]
    public void Color_ShouldBeSetClearedAndComparedWithoutCase()
    {
        var original = Original();
        original.Color = "#1A2B3C";

        var sameColor = original.Copy();
        sameColor.Color = "#1a2b3c";
        Assert.False(ArticleChangesBuilder.Build(original, sameColor).HasChanges);

        var changed = original.Copy();
        changed.Color = "#ff0000";
        Assert.Equal("#FF0000", ArticleChangesBuilder.Build(original, changed).Fields!.Color);

        var cleared = original.Copy();
        cleared.Color = null;
        var fields = ArticleChangesBuilder.Build(original, cleared).Fields!;
        Assert.True(fields.RemoveColor);
        Assert.Null(fields.Color);
    }

    [Fact]
    public void Color_ShouldBelongToTheGeneralTopic()
    {
        var edited = Original();
        edited.Color = "#FF0000";

        Assert.Equal("#FF0000", ArticleChangesBuilder.Build(Original(), edited, ArticleTabs.General).Fields!.Color);
        Assert.False(ArticleChangesBuilder.Build(Original(), edited, ArticleTabs.Physical).HasChanges);
    }
}

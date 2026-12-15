using Fargo.Web.Partitions;

namespace Fargo.Web.Tests;

public class PartitionChangesBuilderTests
{
    private static readonly Guid Parent = Guid.NewGuid();
    private static readonly Guid OtherParent = Guid.NewGuid();

    private static PartitionEditModel Original() => new() { Name = "Warehouse A", Description = "North", ParentGuid = Parent };

    [Fact]
    public void WithoutChanges_ShouldSendNothing()
        => Assert.False(PartitionChangesBuilder.Build(Original(), Original()).HasChanges);

    [Fact]
    public void ShouldSendOnlyTheChangedFields()
    {
        var edited = Original();
        edited.Name = "  Warehouse North ";

        var changes = PartitionChangesBuilder.Build(Original(), edited);

        Assert.Equal("Warehouse North", changes.Fields?.Name);
        Assert.Null(changes.Fields?.Description);
        Assert.Null(changes.NewParentGuid);
    }

    [Fact]
    public void AClearedDescription_ShouldBeSentAsEmptyText()
    {
        var edited = Original();
        edited.Description = " ";

        Assert.Equal(string.Empty, PartitionChangesBuilder.Build(Original(), edited).Fields?.Description);
    }

    [Fact]
    public void ANewParent_ShouldBeSentAlone()
    {
        var edited = Original();
        edited.ParentGuid = OtherParent;

        var changes = PartitionChangesBuilder.Build(Original(), edited);

        Assert.Null(changes.Fields);
        Assert.Equal(OtherParent, changes.NewParentGuid);
    }

    [Fact]
    public void ATopic_ShouldOnlySendItsOwnChanges()
    {
        var edited = Original();
        edited.Name = "Renamed";
        edited.ParentGuid = OtherParent;

        var general = PartitionChangesBuilder.Build(Original(), edited, PartitionTabs.General);
        var hierarchy = PartitionChangesBuilder.Build(Original(), edited, PartitionTabs.Hierarchy);

        Assert.Equal("Renamed", general.Fields?.Name);
        Assert.Null(general.NewParentGuid);
        Assert.Null(hierarchy.Fields);
        Assert.Equal(OtherParent, hierarchy.NewParentGuid);
    }

    [Fact]
    public void WithSaved_ShouldKeepTheSavedPartsAsTheNewStart()
    {
        var edited = Original();
        edited.Name = "Renamed";
        edited.ParentGuid = OtherParent;

        var start = PartitionEditModel.WithSaved(Original(), edited, [PartitionSavePart.Fields]);

        Assert.Equal("Renamed", start.Name);
        Assert.Equal(Parent, start.ParentGuid);
    }
}

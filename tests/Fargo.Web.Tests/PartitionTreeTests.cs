using Fargo.Web.Partitions;
using System.Globalization;

namespace Fargo.Web.Tests;

public class PartitionTreeTests
{
    private static readonly Guid Global = Guid.NewGuid();
    private static readonly Guid WarehouseA = Guid.NewGuid();
    private static readonly Guid WarehouseB = Guid.NewGuid();
    private static readonly Guid Receiving = Guid.NewGuid();
    private static readonly Guid Shipping = Guid.NewGuid();

    public PartitionTreeTests() => CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en");

    private static PartitionItem P(Guid guid, string name, Guid? parent, string? description = null)
        => new(guid, name, description, parent, parent is null);

    private static PartitionTree Full() => new(
    [
        P(Shipping, "Shipping", WarehouseA),
        P(WarehouseB, "Warehouse B", Global),
        P(Receiving, "Receiving", WarehouseA, "Goods in"),
        P(WarehouseA, "Warehouse A", Global),
        P(Global, "Global", null)
    ]);

    [Fact]
    public void ShouldNestEachPartitionUnderItsParentWithSiblingsByName()
    {
        var tree = Full();

        Assert.Equal([Global], tree.Roots.Select(r => r.Guid));
        Assert.Equal(["Warehouse A", "Warehouse B"], tree.ChildrenOf(Global).Select(c => c.Name));
        Assert.Equal(["Receiving", "Shipping"], tree.ChildrenOf(WarehouseA).Select(c => c.Name));
        Assert.Empty(tree.ChildrenOf(Shipping));
        Assert.Equal(5, tree.Count);
    }

    [Fact]
    public void APartitionWhoseParentIsNotVisible_ShouldBeARoot()
    {
        // A user granted Warehouse A only does not see the global partition.
        var tree = new PartitionTree(
        [
            P(WarehouseA, "Warehouse A", Global),
            P(Receiving, "Receiving", WarehouseA),
            P(WarehouseB, "Warehouse B", Global)
        ]);

        Assert.Equal(["Warehouse A", "Warehouse B"], tree.Roots.Select(r => r.Name));
        Assert.Null(tree.VisibleParentOf(WarehouseA));
        Assert.Equal(WarehouseA, tree.VisibleParentOf(Receiving)?.Guid);
    }

    [Fact]
    public void ACycleInTheData_ShouldNotLoopAndShouldKeepEveryPartition()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        var tree = new PartitionTree([P(a, "A", b), P(b, "B", a)]);

        Assert.Equal(2, tree.Count);
        Assert.Single(tree.Roots);
        Assert.Equal(2, tree.Roots.Count + tree.ChildrenOf(tree.Roots[0].Guid).Count);
    }

    [Fact]
    public void AncestorsAndPath_ShouldGoFromTheRootDown()
    {
        var tree = Full();

        Assert.Equal([Global, WarehouseA], tree.AncestorsOf(Receiving).Select(a => a.Guid));
        Assert.Empty(tree.AncestorsOf(Global));
        Assert.Equal("Global / Warehouse A / Receiving", tree.PathText(Receiving));
    }

    [Fact]
    public void Descendants_ShouldIncludeEveryLevelButNotThePartition()
    {
        var tree = Full();

        Assert.Equal(new HashSet<Guid> { WarehouseA, WarehouseB, Receiving, Shipping }, tree.DescendantsOf(Global));
        Assert.Equal(new HashSet<Guid> { Receiving, Shipping }, tree.DescendantsOf(WarehouseA));
        Assert.Empty(tree.DescendantsOf(Shipping));
    }

    [Fact]
    public void Filter_ShouldKeepTheMatchesAndOpenTheirAncestors()
    {
        var filter = Full().Filter("ship");

        Assert.True(filter.IsSearch);
        Assert.Equal(new HashSet<Guid> { Shipping }, filter.Matches);
        Assert.Equal(new HashSet<Guid> { Shipping, WarehouseA, Global }, filter.Visible);
        Assert.Equal(new HashSet<Guid> { WarehouseA, Global }, filter.Open);
    }

    [Fact]
    public void Filter_ShouldMatchTheDescriptionAndIgnoreCaseAndAccents()
    {
        var tree = new PartitionTree([P(Global, "Global", null), P(Receiving, "Recepção", Global, "Goods in")]);

        Assert.True(tree.Filter("GOODS").IsMatch(Receiving));
        Assert.True(tree.Filter("recepcao").IsMatch(Receiving));
    }

    [Fact]
    public void Filter_WithoutASearch_ShouldShowEverythingAndOpenNothing()
    {
        var filter = Full().Filter("  ");

        Assert.False(filter.IsSearch);
        Assert.Equal(5, filter.Visible.Count);
        Assert.Empty(filter.Open);
    }
}

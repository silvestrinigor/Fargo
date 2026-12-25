using Fargo.Web.Items;

namespace Fargo.Web.Tests;

public class ItemSearchTreeTests
{
    private static readonly Guid Shelf = Guid.NewGuid();
    private static readonly Guid Box = Guid.NewGuid();
    private static readonly Guid Bolt = Guid.NewGuid();
    private static readonly Guid Loose = Guid.NewGuid();
    private static readonly Guid Hidden = Guid.NewGuid();
    private static readonly Guid InHidden = Guid.NewGuid();

    private static ItemListItem I(Guid guid, Guid? parent = null, bool container = false)
        => new(guid, Guid.NewGuid(), parent, container, false, ItemStatuses.Active, null, null);

    [Fact]
    public void ShouldNestEachMatchUnderTheContainersThatHoldIt()
    {
        var placement = ItemSearchTree.Place([I(Bolt, Box), I(Box, Shelf, true), I(Shelf, container: true), I(Loose)]);

        Assert.Equivalent(new[] { Shelf, Loose }, placement.Roots.Select(i => i.Guid));
        Assert.Equal([Box], placement.Children[Shelf].Select(i => i.Guid));
        Assert.Equal([Bolt], placement.Children[Box].Select(i => i.Guid));
        Assert.Equivalent(new[] { Shelf, Box }, placement.Open);
    }

    [Fact]
    public void ShouldPutAnItemWhoseContainerIsNotKnownAtTheTop()
    {
        var placement = ItemSearchTree.Place([I(InHidden, Hidden)]);

        Assert.Equal([InHidden], placement.Roots.Select(i => i.Guid));
        Assert.Empty(placement.Open);
    }

    [Fact]
    public void ShouldAskOnlyForParentsThatAreNeitherKnownNorRestricted()
    {
        IReadOnlySet<Guid> restricted = new HashSet<Guid> { Hidden };

        var missing = ItemSearchTree.MissingParents([I(Bolt, Box), I(Box, Shelf, true), I(InHidden, Hidden), I(Loose)], restricted);

        Assert.Equal([Shelf], missing);
    }

    [Fact]
    public void ShouldShowAMatchOnceWhenItIsAlsoAContainerOfAnotherMatch()
    {
        var placement = ItemSearchTree.Place([I(Box, container: true), I(Bolt, Box), I(Box, container: true)]);

        Assert.Equal([Box], placement.Roots.Select(i => i.Guid));
        Assert.Equal([Bolt], placement.Children[Box].Select(i => i.Guid));
    }
}

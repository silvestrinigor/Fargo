using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Assemblies;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using UnitsNet;
using UnitsNet.NumberExtensions.NumberToScalar;

namespace Fargo.Core.Tests.Assemblies;

public class AssemblyTests
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Who = Guid.Parse("7a1c0000-0000-4000-8000-0000000000ac");

    private static Article Component(ArticleTrackingMode mode = ArticleTrackingMode.Entity)
        => Article.NewArticle(new Name($"Component {Guid.NewGuid()}"), mode);

    private static Article Kit(ArticleTrackingMode mode = ArticleTrackingMode.Entity)
        => Article.NewArticleKit(new Name($"Kit {Guid.NewGuid()}"), [(Component(mode), 2.Amount())]);

    [Fact]
    public void NewAssemble_RecordsTheOperation()
    {
        var kit = Kit();
        var source = Guid.NewGuid();
        var destination = Guid.NewGuid();

        var assembly = Assembly.NewAssemble(kit, 3.Amount(), source, destination, Instant, Who);

        Assert.Equal(AssemblyDirection.Assemble, assembly.Direction);
        Assert.Equal(kit.Guid, assembly.ArticleGuid);
        Assert.Equal(3, assembly.Quantity.Value);
        Assert.Equal(source, assembly.SourceContainerGuid);
        Assert.Equal(destination, assembly.DestinationContainerGuid);
        Assert.Equal(Who, assembly.ActorGuid);
        Assert.NotEqual(Guid.Empty, assembly.Guid);
    }

    [Fact]
    public void NewAssemble_RejectsAnArticleThatIsNotAKitOrPack()
    {
        var plain = Article.NewArticle(new Name("Plain"));

        Assert.Throws<FargoCoreException>(
            () => Assembly.NewAssemble(plain, 1.Amount(), Guid.NewGuid(), Guid.NewGuid(), Instant, Who));
    }

    [Fact]
    public void NewAssemble_RejectsANonPositiveQuantity()
    {
        var kit = Kit();

        Assert.Throws<FargoCoreException>(
            () => Assembly.NewAssemble(kit, 0.Amount(), Guid.NewGuid(), Guid.NewGuid(), Instant, Who));
    }

    [Fact]
    public void NewAssemble_RejectsAFractionalQuantityForAnEntityTrackedKit()
    {
        var kit = Kit(ArticleTrackingMode.Entity);

        Assert.Throws<FargoCoreException>(
            () => Assembly.NewAssemble(kit, 1.5.Amount(), Guid.NewGuid(), Guid.NewGuid(), Instant, Who));
    }

    [Fact]
    public void NewDisassemble_AllowsAFractionalQuantityForAnEventTrackedKit()
    {
        var kit = Kit(ArticleTrackingMode.Event);

        var assembly = Assembly.NewDisassemble(kit, 1.5.Amount(), Guid.NewGuid(), Guid.NewGuid(), Instant, Who);

        Assert.Equal(AssemblyDirection.Disassemble, assembly.Direction);
        Assert.Equal(1.5, assembly.Quantity.Value);
    }
}

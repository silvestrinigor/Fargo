using Fargo.Cli.Commands.Items;
using Fargo.Cli.Commands.Stock;
using Fargo.Client;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;

namespace Fargo.Cli.Tests.Commands;

public class StockCommandTests
{
    private static readonly string Guid1 = Guid.NewGuid().ToString();

    private static readonly string Guid2 = Guid.NewGuid().ToString();

    private static FargoApiClient Client()
        => new(new HttpClientRequestAdapter(new AnonymousAuthenticationProvider()));

    private static StockCommand Stock() => new(Client());

    private static ItemsCommand Items() => new(Client());

    [Fact]
    public void TheStockGroup_HasOneCommandPerStockOperationAndAList()
    {
        Assert.Equal(
            ["add", "assemble", "disassemble", "found", "list", "lost", "move", "remove"],
            Stock().Subcommands.Select(c => c.Name).Order());
    }

    [Theory]
    [InlineData("add")]
    [InlineData("remove")]
    [InlineData("lost")]
    [InlineData("found")]
    [InlineData("assemble")]
    [InlineData("disassemble")]
    public void AContainerOperation_ParsesWithArticleQuantityAndContainer(string verb)
    {
        var result = Stock().Parse([verb, "--article", Guid1, "--quantity", "5", "--container", Guid2]);

        Assert.Empty(result.Errors);
    }

    [Fact]
    public void AMove_NeedsBothContainers()
    {
        var withBoth = Stock().Parse(["move", "--article", Guid1, "--quantity", "5", "--from", Guid1, "--to", Guid2]);
        var withoutTo = Stock().Parse(["move", "--article", Guid1, "--quantity", "5", "--from", Guid1]);

        Assert.Empty(withBoth.Errors);
        Assert.NotEmpty(withoutTo.Errors);
    }

    [Fact]
    public void TheStockList_FiltersByArticleContainerAndCorrelation()
    {
        var result = Stock().Parse(["list", "--article", Guid1, "--container", Guid2, "--correlation", Guid1]);

        Assert.Empty(result.Errors);
    }

    [Fact]
    public void TheItemEventsList_FiltersByItemAndCorrelation()
    {
        var result = Items().Parse(["item-events", "--item", Guid1, "--correlation", Guid2]);

        Assert.Empty(result.Errors);
    }
}

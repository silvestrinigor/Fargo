using Fargo.Cli.Commands.Items;
using Fargo.Client;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;

namespace Fargo.Cli.Tests.Commands;

public class StockEventCommandTests
{
    private static readonly string Guid1 = Guid.NewGuid().ToString();

    private static readonly string Guid2 = Guid.NewGuid().ToString();

    private static ItemsCommand Items()
        => new(new FargoApiClient(new HttpClientRequestAdapter(new AnonymousAuthenticationProvider())));

    [Fact]
    public void TheEventGroup_HasOneCommandPerStockOperation()
    {
        var events = Assert.Single(Items().Subcommands, c => c.Name == "event");

        Assert.Equal(
            ["add", "assemble", "disassemble", "found", "lost", "move", "remove"],
            events.Subcommands.Select(c => c.Name).Order());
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
        var result = Items().Parse(["event", verb, "--article", Guid1, "--quantity", "5", "--container", Guid2]);

        Assert.Empty(result.Errors);
    }

    [Fact]
    public void AMove_NeedsBothContainers()
    {
        var withBoth = Items().Parse(["event", "move", "--article", Guid1, "--quantity", "5", "--from", Guid1, "--to", Guid2]);
        var withoutTo = Items().Parse(["event", "move", "--article", Guid1, "--quantity", "5", "--from", Guid1]);

        Assert.Empty(withBoth.Errors);
        Assert.NotEmpty(withoutTo.Errors);
    }

    [Fact]
    public void TheItemEventsList_FiltersByArticleAndCorrelation()
    {
        var result = Items().Parse(["item-events", "--article", Guid1, "--correlation", Guid2]);

        Assert.Empty(result.Errors);
    }
}

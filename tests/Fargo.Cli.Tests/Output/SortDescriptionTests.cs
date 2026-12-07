using Fargo.Cli.Output;
using Fargo.Client.Models;

namespace Fargo.Cli.Tests.Output;

public class SortDescriptionTests
{
    [Fact]
    public void Describe_WhenDescending_SaysDescending()
        => Assert.Equal(
            "occurredat descending",
            SortDescription.Describe(new Sort { Field = "occurredat", Direction = SortDirection.Descending }));

    [Fact]
    public void Describe_WhenAscending_SaysAscending()
        => Assert.Equal(
            "name ascending",
            SortDescription.Describe(new Sort { Field = "name", Direction = SortDirection.Ascending }));

    [Fact]
    public void Describe_WhenNoSortReported_ReturnsNull()
    {
        Assert.Null(SortDescription.Describe(null));
        Assert.Null(SortDescription.Describe(new Sort()));
    }
}

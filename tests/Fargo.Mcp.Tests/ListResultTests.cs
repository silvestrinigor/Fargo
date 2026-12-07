using Fargo.Client.Models;
using Fargo.Mcp.Tools;

namespace Fargo.Mcp.Tests;

public class ListResultTests
{
    [Fact]
    public void From_WhenServerReportsSort_DescribesIt()
    {
        var result = ListResult<string>.From(
            ["a"], 7, 2, 3, true, new Sort { Field = "occurredat", Direction = SortDirection.Descending });

        Assert.Equal(["a"], result.Items);
        Assert.Equal(7, result.TotalCount);
        Assert.Equal(2, result.Page);
        Assert.Equal(3, result.TotalPages);
        Assert.True(result.HasNextPage);
        Assert.Equal("occurredat descending", result.Sort);
    }

    [Fact]
    public void From_WhenSortAscending_SaysAscending()
    {
        var result = ListResult<string>.From(
            [], 0, 1, 0, false, new Sort { Field = "name", Direction = SortDirection.Ascending });

        Assert.Equal("name ascending", result.Sort);
    }

    [Fact]
    public void From_WhenServerReturnedNothing_ReturnsAnEmptyPage()
    {
        var result = ListResult<string>.From(null, null, null, null, null, null);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(1, result.Page);
        Assert.False(result.HasNextPage);
        Assert.Null(result.Sort);
    }
}

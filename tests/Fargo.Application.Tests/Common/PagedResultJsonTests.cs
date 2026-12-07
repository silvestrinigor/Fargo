using Fargo.Application.Common.Paging;
using System.Text.Json;

namespace Fargo.Application.Tests.Common;

public class PagedResultJsonTests
{
    [Fact]
    public void Serialize_IncludesTheAppliedSortWithADirectionName()
    {
        var result = new PagedResult<string>(["a"], 1, 1, 10, new Sort("occurredat", SortDirection.Descending));

        var json = JsonDocument.Parse(JsonSerializer.Serialize(result, JsonSerializerOptions.Web)).RootElement;

        var sort = json.GetProperty("sort");
        Assert.Equal("occurredat", sort.GetProperty("field").GetString());
        Assert.Equal("Descending", sort.GetProperty("direction").GetString());
    }
}

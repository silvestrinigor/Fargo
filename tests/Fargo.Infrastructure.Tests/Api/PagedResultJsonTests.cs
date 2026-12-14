using Fargo.Application.Common.Paging;
using Fargo.RestApi.JsonConverters;
using System.Text.Json;

namespace Fargo.Infrastructure.Tests.Api;

public class PagedResultJsonTests
{
    private static readonly JsonSerializerOptions Options =
        new JsonSerializerOptions(JsonSerializerDefaults.Web).AddFargoJsonConverters();

    [Fact]
    public void Serialize_IncludesTheAppliedSortWithADirectionName()
    {
        var result = new PagedResult<string>(["a"], 1, 1, 10, new Sort("occurredat", SortDirection.Descending));

        var json = JsonDocument.Parse(JsonSerializer.Serialize(result, Options)).RootElement;

        var sort = json.GetProperty("sort");
        Assert.Equal("occurredat", sort.GetProperty("field").GetString());
        Assert.Equal("Descending", sort.GetProperty("direction").GetString());
    }
}

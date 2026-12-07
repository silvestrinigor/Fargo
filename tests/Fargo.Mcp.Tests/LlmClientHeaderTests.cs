using Fargo.Client.Extensions;
using Fargo.Mcp.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Mcp.Tests;

public class LlmClientHeaderTests
{
    [Fact]
    public void AddLlmClientHeader_MarksEveryApiRequestAsAnLlmClient()
    {
        var services = new ServiceCollection();
        services.AddFargoHttpClient(new Uri("https://localhost:7001"));
        services.AddLlmClientHeader();

        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("FargoClientFactory");

        Assert.Equal(
            ["llm"],
            client.DefaultRequestHeaders.GetValues("X-Fargo-Client-Kind"));
    }
}

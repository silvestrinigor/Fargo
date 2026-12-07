using Fargo.Client.Factories;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Mcp.Hosting;

public static class LlmClientHeaderExtensions
{
    public const string HeaderName = "X-Fargo-Client-Kind";

    public const string HeaderValue = "llm";

    /// <summary>
    /// Makes every API request of the MCP server say that an LLM agent is behind it, so the server records it in
    /// the audit log. The header is a hint: the server cannot verify it.
    /// </summary>
    public static IServiceCollection AddLlmClientHeader(this IServiceCollection services)
    {
        services.AddHttpClient<FargoClientFactory>(
            client => client.DefaultRequestHeaders.TryAddWithoutValidation(HeaderName, HeaderValue));

        return services;
    }
}

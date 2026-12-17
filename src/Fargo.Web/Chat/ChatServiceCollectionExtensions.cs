using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Fargo.Web.Chat;

public static class ChatServiceCollectionExtensions
{
    /// <summary>
    /// Registers the AI chat: the configured model client wrapped with content-safety and tool-invocation stages,
    /// the MCP tool connection, the per-user rate limiter and conversation store, and the per-circuit chat service.
    /// Call only when the feature is enabled; the options themselves are bound separately so the UI can read
    /// <see cref="ChatFeatureOptions.Enabled"/> even when this is not called.
    /// </summary>
    public static IServiceCollection AddFargoChat(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(ChatFeatureOptions.SectionName).Get<ChatFeatureOptions>() ?? new();

        // The MCP server's address is resolved by Aspire service discovery (the default handler on every client).
        services.AddHttpClient(McpToolProvider.HttpClientName);

        // The permissive default; replace with a real moderator once a provider is chosen.
        services.TryAddSingleton<IContentSafety, AllowAllContentSafety>();
        services.AddSingleton<ChatRateLimiter>();

        // Pipeline, from outermost to innermost: content-safety screen, then the tool-calling loop over the model.
        services
            .AddChatClient(sp => ChatClientFactory.Create(sp.GetRequiredService<IOptions<ChatFeatureOptions>>().Value))
            .Use((inner, sp) => new GuardrailChatClient(inner, sp.GetRequiredService<IContentSafety>()))
            .UseFunctionInvocation(configure: client =>
                client.MaximumIterationsPerRequest = Math.Max(1, options.MaxToolIterations));

        services.AddScoped<McpToolProvider>();
        services.AddScoped<IMcpToolProvider>(sp => sp.GetRequiredService<McpToolProvider>());
        services.AddSingleton<IChatConversationStore, ChatConversationStore>();
        services.AddScoped<IChatUser, ChatUser>();
        services.AddScoped<ChatService>();

        return services;
    }
}

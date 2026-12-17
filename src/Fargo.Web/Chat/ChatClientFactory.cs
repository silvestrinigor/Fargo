using System.ClientModel;
using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Extensions.AI;
using OpenAI;

namespace Fargo.Web.Chat;

/// <summary>
/// Builds the <see cref="IChatClient"/> for the configured provider. Keeping the provider behind this one seam lets
/// the model be chosen by configuration, so switching provider is a settings change, not a code change.
/// </summary>
internal static class ChatClientFactory
{
    public static IChatClient Create(ChatFeatureOptions options)
    {
        var provider = (options.Provider ?? string.Empty).Trim().ToLowerInvariant();

        // The preview provider needs no model, endpoint or key: it streams a canned reply so the UI can be seen.
        if (provider is "preview" or "fake" or "demo")
        {
            return new PreviewChatClient();
        }

        if (string.IsNullOrWhiteSpace(options.Model))
        {
            throw new InvalidOperationException("Chat:Model is required when the chat feature is enabled.");
        }

        return provider switch
        {
            "openai" => CreateOpenAI(options),
            "azureopenai" => CreateAzureOpenAI(options),
            "openaicompatible" or "ollama" or "githubmodels" => CreateOpenAICompatible(options),
            _ => throw new InvalidOperationException(
                $"Chat:Provider '{options.Provider}' is not supported. Use Preview, OpenAI, AzureOpenAI or OpenAICompatible.")
        };
    }

    private static IChatClient CreateOpenAI(ChatFeatureOptions options)
    {
        var key = Require(options.ApiKey, "Chat:ApiKey");

        return new OpenAIClient(new ApiKeyCredential(key))
            .GetChatClient(options.Model)
            .AsIChatClient();
    }

    private static IChatClient CreateAzureOpenAI(ChatFeatureOptions options)
    {
        var endpoint = new Uri(Require(options.Endpoint, "Chat:Endpoint"));

        // No key means managed identity (DefaultAzureCredential), the recommended path for Azure OpenAI.
        var client = string.IsNullOrWhiteSpace(options.ApiKey)
            ? new AzureOpenAIClient(endpoint, new DefaultAzureCredential())
            : new AzureOpenAIClient(endpoint, new ApiKeyCredential(options.ApiKey));

        return client.GetChatClient(options.Model).AsIChatClient();
    }

    private static IChatClient CreateOpenAICompatible(ChatFeatureOptions options)
    {
        var endpoint = new Uri(Require(options.Endpoint, "Chat:Endpoint"));

        // A local Ollama or an internal gateway may not check a key; send a placeholder so the client still builds.
        var key = string.IsNullOrWhiteSpace(options.ApiKey) ? "not-required" : options.ApiKey;

        return new OpenAIClient(new ApiKeyCredential(key), new OpenAIClientOptions { Endpoint = endpoint })
            .GetChatClient(options.Model)
            .AsIChatClient();
    }

    private static string Require(string? value, string setting)
        => string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"{setting} is required for the configured chat provider.")
            : value;
}

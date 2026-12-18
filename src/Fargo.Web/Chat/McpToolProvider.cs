using Fargo.Client.Authentication;
using Fargo.Web.Authentication;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using System.Net.Http.Headers;

namespace Fargo.Web.Chat;

/// <summary>
/// Supplies the chat model with the Fargo MCP tools the signed-in user may call.
/// </summary>
public interface IMcpToolProvider
{
    Task<IReadOnlyList<AITool>> GetToolsAsync(CancellationToken cancellationToken = default);

    Task AuthorizeAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Connects the signed-in user's circuit to the Fargo MCP server and exposes its tools to the chat model, filtered to
/// the allow-list. One instance per circuit: the connection carries this user's token and is never shared.
/// </summary>
/// <remarks>
/// The user's own Fargo access token is sent as the bearer on every MCP call, so the MCP server (and the API behind
/// it) enforce exactly this user's permissions. The token is refreshed at the start of each message and never logged.
/// </remarks>
public sealed class McpToolProvider(
    IHttpClientFactory httpClients,
    CurrentUserApi currentUser,
    UserFargoClients clients,
    IOptions<ChatFeatureOptions> options,
    ILoggerFactory loggerFactory) : IMcpToolProvider, IAsyncDisposable
{
    public const string HttpClientName = "fargo-mcp";

    private readonly ChatFeatureOptions _options = options.Value;

    private HttpClient? _http;
    private IFargoAccessTokenSource? _tokenSource;
    private McpClient? _client;
    private IReadOnlyList<AITool>? _tools;

    /// <summary>
    /// The allowed MCP tools, discovered once per circuit. Refreshes the bearer token before connecting.
    /// </summary>
    /// <exception cref="InvalidOperationException">The session has no valid token.</exception>
    public async Task<IReadOnlyList<AITool>> GetToolsAsync(CancellationToken cancellationToken = default)
    {
        // No allowed tools (or the offline preview) means nothing to expose, so do not connect to the MCP server.
        if (_options.IsPreview || _options.Mcp.AllowedTools.Count == 0)
        {
            return [];
        }

        await AuthorizeAsync(cancellationToken);

        if (_tools is not null)
        {
            return _tools;
        }

        var client = await ConnectAsync(cancellationToken);

        var discovered = await client.ListToolsAsync(cancellationToken: cancellationToken);

        var allowed = _options.Mcp.AllowedTools;

        // Enforce the policy as well as the allow-list: write tools are withheld unless explicitly enabled.
        _tools = discovered
            .Where(tool => ChatToolPolicy.IsAllowed(tool.Name, allowed, _options.AllowWriteTools))
            .Cast<AITool>()
            .ToList();

        return _tools;
    }

    /// <summary>
    /// Refreshes the token and attaches it to the MCP connection, so the next message runs with a valid token. Call
    /// before each user message. A no-op when no tools are allowed, so the MCP server is not required then.
    /// </summary>
    public async Task AuthorizeAsync(CancellationToken cancellationToken = default)
    {
        if (_options.IsPreview || _options.Mcp.AllowedTools.Count == 0)
        {
            return;
        }

        var sessionId = await currentUser.GetSessionIdAsync();

        _tokenSource ??= clients.GetAccessTokenSource(sessionId);

        var token = await _tokenSource.GetAccessTokenAsync(cancellationToken)
            ?? throw new InvalidOperationException("The signed-in session has no access token.");

        EnsureHttpClient().DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private HttpClient EnsureHttpClient()
        // The address is resolved by Aspire service discovery (see AddFargoChat); the token is set per message above.
        => _http ??= httpClients.CreateClient(HttpClientName);

    private async Task<McpClient> ConnectAsync(CancellationToken cancellationToken)
    {
        if (_client is not null)
        {
            return _client;
        }

        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                // The MCP SDK accepts only http or https here, so the "https+http" form is not allowed. Service
                // discovery still resolves the host, picking the endpoint that matches the scheme.
                Endpoint = new Uri("https://fargo-mcp/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
                Name = "fargo-mcp"
            },
            EnsureHttpClient(),
            loggerFactory,
            ownsHttpClient: false);

        _client = await McpClient.CreateAsync(transport, loggerFactory: loggerFactory, cancellationToken: cancellationToken);

        return _client;
    }

    public async ValueTask DisposeAsync()
    {
        if (_client is not null)
        {
            await _client.DisposeAsync();
        }

        _http?.Dispose();
    }
}

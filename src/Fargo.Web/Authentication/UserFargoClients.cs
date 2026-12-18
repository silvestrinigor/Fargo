using Fargo.Client;
using Fargo.Client.Authentication;
using Fargo.Client.Factories;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Kiota.Abstractions.Authentication;

namespace Fargo.Web.Authentication;

/// <summary>
/// Creates Fargo API clients that send the access token of one signed-in session and refresh it before it expires.
/// </summary>
/// <remarks>
/// <para>
/// The client registered by <c>AddFargo</c> shares one token store for the whole process, which only suits the
/// anonymous login call. A user's requests must carry that user's tokens, so each session gets its own store.
/// </para>
/// <para>
/// The API revokes a refresh token when it is used, so two refreshes of one session must not overlap. The refresher
/// serializes them, so the same instance is shared by every circuit and request of a session. The lock is per process:
/// behind a load balancer, route a session to one instance.
/// </para>
/// </remarks>
public sealed class UserFargoClients(
    IHttpClientFactory httpClients,
    TokenSessionStore sessions,
    IMemoryCache cache)
{
    // The name AddHttpClient<FargoClientFactory> gives the client, so it keeps the configured address and handlers.
    private static readonly string ApiHttpClientName = nameof(FargoClientFactory);

    public FargoApiClient Create(string sessionId)
    {
        ArgumentException.ThrowIfNullOrEmpty(sessionId);

        var store = new SessionTokenStore(sessionId, sessions);

        var refresher = cache.GetOrCreate("fargo:refresher:" + sessionId, entry =>
        {
            entry.SlidingExpiration = AuthConstants.SessionLifetime;

            return new FargoTokenRefresher(
                () => httpClients.CreateClient(FargoAuthenticationServiceCollectionExtensions.HttpClientName),
                store);
        })!;

        var tokenSource = new RefreshingAccessTokenSource(refresher, store);

        var authentication = new BaseBearerTokenAuthenticationProvider(new FargoAccessTokenProvider(tokenSource));

        return new FargoClientFactory(httpClients.CreateClient(ApiHttpClientName), authentication).GetClient();
    }

    /// <summary>
    /// A token source for one session that refreshes the access token before it expires, for callers that send the
    /// token themselves (for example as a bearer header to the MCP server) rather than through the API client.
    /// </summary>
    /// <remarks>
    /// Shares the per-session refresher with <see cref="Create"/>, so refreshes of the same session stay serialized
    /// and never send a revoked refresh token.
    /// </remarks>
    public IFargoAccessTokenSource GetAccessTokenSource(string sessionId)
    {
        ArgumentException.ThrowIfNullOrEmpty(sessionId);

        var store = new SessionTokenStore(sessionId, sessions);

        var refresher = cache.GetOrCreate("fargo:refresher:" + sessionId, entry =>
        {
            entry.SlidingExpiration = AuthConstants.SessionLifetime;

            return new FargoTokenRefresher(
                () => httpClients.CreateClient(FargoAuthenticationServiceCollectionExtensions.HttpClientName),
                store);
        })!;

        return new RefreshingAccessTokenSource(refresher, store);
    }
}

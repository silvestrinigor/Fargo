using System.Text.Json;
using Fargo.Client.Authentication;
using Microsoft.Extensions.Caching.Distributed;

namespace Fargo.Web.Authentication;

/// <summary>
/// Stores a user's Fargo tokens in the distributed cache (Redis), keyed by the
/// session id carried in the auth cookie.
/// </summary>
/// <remarks>
/// Keeping tokens in the distributed cache rather than process memory lets a
/// session survive an app restart and lets any instance behind a load balancer
/// serve the request. The tokens never leave the server.
/// </remarks>
public sealed class TokenSessionStore(IDistributedCache cache)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Parks tokens under a one-time ticket the sign-in endpoint redeems.
    /// </summary>
    public Task StoreTicketAsync(string ticket, AuthTokens tokens, CancellationToken cancellationToken = default)
        => SetAsync(AuthConstants.TicketKeyPrefix + ticket, tokens, AuthConstants.TicketLifetime, cancellationToken);

    /// <summary>
    /// Reads and removes the tokens for a one-time ticket. Returns <see langword="null"/> when the
    /// ticket is unknown or expired.
    /// </summary>
    public async Task<AuthTokens?> RedeemTicketAsync(string ticket, CancellationToken cancellationToken = default)
    {
        var key = AuthConstants.TicketKeyPrefix + ticket;

        var tokens = await GetAsync(key, cancellationToken);

        if (tokens is not null)
        {
            await cache.RemoveAsync(key, cancellationToken);
        }

        return tokens;
    }

    public Task SaveSessionAsync(string sessionId, AuthTokens tokens, CancellationToken cancellationToken = default)
        => SetAsync(AuthConstants.SessionKeyPrefix + sessionId, tokens, AuthConstants.SessionLifetime, cancellationToken);

    public Task<AuthTokens?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default)
        => GetAsync(AuthConstants.SessionKeyPrefix + sessionId, cancellationToken);

    public Task RemoveSessionAsync(string sessionId, CancellationToken cancellationToken = default)
        => cache.RemoveAsync(AuthConstants.SessionKeyPrefix + sessionId, cancellationToken);

    private async Task SetAsync(string key, AuthTokens tokens, TimeSpan ttl, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(tokens, JsonOptions);

        await cache.SetAsync(
            key,
            payload,
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = ttl },
            cancellationToken);
    }

    private async Task<AuthTokens?> GetAsync(string key, CancellationToken cancellationToken)
    {
        var payload = await cache.GetAsync(key, cancellationToken);

        return payload is null ? null : JsonSerializer.Deserialize<AuthTokens>(payload, JsonOptions);
    }
}

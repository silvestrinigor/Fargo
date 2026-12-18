using Fargo.Client.Authentication;

namespace Fargo.Web.Authentication;

/// <summary>
/// The Fargo tokens of one signed-in session, kept in the distributed cache under the session id of the auth cookie.
/// </summary>
/// <remarks>
/// Lets the shared token refresher read and rotate the tokens of one user without touching anyone else's.
/// </remarks>
public sealed class SessionTokenStore(string sessionId, TokenSessionStore sessions) : ITokenStore
{
    public Task<AuthTokens?> GetAsync(CancellationToken cancellationToken = default)
        => sessions.GetSessionAsync(sessionId, cancellationToken);

    public Task SetAsync(AuthTokens tokens, CancellationToken cancellationToken = default)
        => sessions.SaveSessionAsync(sessionId, tokens, cancellationToken);

    public Task ClearAsync(CancellationToken cancellationToken = default)
        => sessions.RemoveSessionAsync(sessionId, cancellationToken);
}

using Fargo.Client;
using Fargo.Client.ErrorHandling;
using Microsoft.AspNetCore.Components.Authorization;
using System.Security.Claims;

namespace Fargo.Web.Authentication;

/// <summary>
/// The Fargo API client of the signed-in user: it sends that user's tokens, not the process-wide ones.
/// </summary>
public sealed class CurrentUserApi(AuthenticationStateProvider authentication, UserFargoClients clients)
{
    private string? sessionId;
    private Guid? userId;
    private FargoApiClient? client;

    /// <exception cref="NoSessionException">There is no signed-in session.</exception>
    public async Task<string> GetSessionIdAsync()
    {
        if (sessionId is not null)
        {
            return sessionId;
        }

        // Cached for the circuit: a Blazor Server sign-out tears down the circuit, so the session cannot change
        // under a live instance. Subscribing to AuthenticationStateChanged would add no correctness here.
#pragma warning disable BL0013
        var state = await authentication.GetAuthenticationStateAsync();
#pragma warning restore BL0013

        sessionId = state.User.FindFirstValue(AuthConstants.SessionIdClaim)
            ?? throw new NoSessionException();

        return sessionId;
    }

    /// <summary>
    /// The signed-in user's stable identifier (from <c>GET /v1/identity/me</c>), cached for the circuit. Use it to
    /// key per-user data that must outlive a single session, such as chat history.
    /// </summary>
    /// <exception cref="NoSessionException">There is no signed-in session.</exception>
    public async Task<Guid> GetUserIdAsync(CancellationToken cancellationToken = default)
    {
        if (userId is { } cached)
        {
            return cached;
        }

        var me = await (await GetClientAsync()).V1.Identity.Me.GetAsync(cancellationToken: cancellationToken);

        userId = me?.Guid ?? throw new NoSessionException();

        return userId.Value;
    }

    /// <exception cref="NoSessionException">There is no signed-in session.</exception>
    public async Task<FargoApiClient> GetClientAsync()
        => client ??= clients.Create(await GetSessionIdAsync());

    /// <summary>
    /// Whether the exception means the user must sign in again.
    /// </summary>
    public static bool IsSessionExpired(Exception exception)
        => exception is UnauthorizedApiException or NoSessionException;
}

/// <summary>
/// The request has no signed-in session behind it.
/// </summary>
public sealed class NoSessionException() : Exception("There is no signed-in session.");

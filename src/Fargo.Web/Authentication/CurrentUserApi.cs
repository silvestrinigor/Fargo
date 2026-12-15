using System.Security.Claims;
using Fargo.Client;
using Fargo.Client.ErrorHandling;
using Microsoft.AspNetCore.Components.Authorization;

namespace Fargo.Web.Authentication;

/// <summary>
/// The Fargo API client of the signed-in user: it sends that user's tokens, not the process-wide ones.
/// </summary>
public sealed class CurrentUserApi(AuthenticationStateProvider authentication, UserFargoClients clients)
{
    private string? sessionId;
    private FargoApiClient? client;

    /// <exception cref="NoSessionException">There is no signed-in session.</exception>
    public async Task<string> GetSessionIdAsync()
    {
        if (sessionId is not null)
        {
            return sessionId;
        }

        var state = await authentication.GetAuthenticationStateAsync();

        sessionId = state.User.FindFirstValue(AuthConstants.SessionIdClaim)
            ?? throw new NoSessionException();

        return sessionId;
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
using Fargo.Client;
using Fargo.Client.Authentication;
using Fargo.Client.Extensions;
using Fargo.Client.Models;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.WorkflowTest;

/// <summary>
/// Builds independent, authenticated <see cref="FargoApiClient"/> instances for
/// a given user. Each client gets its own service provider and therefore its own
/// singleton <see cref="ITokenStore"/>, so sessions for different users never
/// share a token. This lets the workflow act as the admin and, simultaneously,
/// as freshly-created restricted users to verify authorization boundaries.
/// </summary>
internal sealed class FargoClientBuilder(Uri server)
{
    private readonly Uri _server = server;

    /// <summary>
    /// Logs in as the given user and returns a client whose requests carry that
    /// user's access token. Throws when authentication does not yield a complete
    /// token set.
    /// </summary>
    public async Task<FargoApiClient> CreateAuthenticatedClientAsync(
        string username,
        string password,
        CancellationToken cancellationToken)
    {
        var services = new ServiceCollection();
        services.AddFargo(_server);
        var provider = services.BuildServiceProvider();

        var client = provider.GetRequiredService<FargoApiClient>();
        var tokenStore = provider.GetRequiredService<ITokenStore>();

        var auth = await client.V1.Identity.Login.PostAsync(
            new IdentityLoginDto { Nameid = username, Password = password },
            cancellationToken: cancellationToken);

        if (auth?.AccessToken is null || auth.RefreshToken is null || auth.ExpiresAt is null)
        {
            throw new InvalidOperationException(
                $"Login for '{username}' did not return a complete token set.");
        }

        await tokenStore.SetAsync(
            new AuthTokens(auth.AccessToken, auth.RefreshToken, auth.ExpiresAt.Value),
            cancellationToken);

        return client;
    }

    /// <summary>
    /// Exchanges service-account client credentials for a short-lived access
    /// token and returns a client whose requests carry it. Throws when the
    /// exchange does not yield a token.
    /// </summary>
    /// <remarks>
    /// Service tokens are not refreshable (the API issues no refresh token), so
    /// a placeholder refresh token is stored; the default access-token source
    /// sends the stored token as is and never tries to refresh it.
    /// </remarks>
    public async Task<FargoApiClient> CreateServiceAccountClientAsync(
        string clientId,
        string clientSecret,
        CancellationToken cancellationToken)
    {
        var services = new ServiceCollection();
        services.AddFargo(_server);
        var provider = services.BuildServiceProvider();

        var client = provider.GetRequiredService<FargoApiClient>();
        var tokenStore = provider.GetRequiredService<ITokenStore>();

        var token = await client.V1.Identity.ServiceToken.PostAsync(
            new ServiceTokenRequestDto { ClientId = clientId, ClientSecret = clientSecret },
            cancellationToken: cancellationToken);

        if (token?.AccessToken is null || token.ExpiresAt is null)
        {
            throw new InvalidOperationException(
                $"Service-token exchange for '{clientId}' did not return an access token.");
        }

        await tokenStore.SetAsync(
            new AuthTokens(token.AccessToken, string.Empty, token.ExpiresAt.Value),
            cancellationToken);

        return client;
    }
}

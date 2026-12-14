using Fargo.Client;
using Fargo.Client.Authentication;
using Fargo.Client.ErrorHandling;
using Fargo.Client.Models;

namespace Fargo.Web.Authentication;

/// <summary>
/// Validates credentials against the Fargo API and parks the issued tokens under
/// a one-time ticket the sign-in endpoint redeems to write the auth cookie.
/// </summary>
public sealed class FargoLoginService(FargoApiClient client, TokenSessionStore sessions)
{
    public async Task<LoginResult> LoginAsync(string username, string password, CancellationToken cancellationToken = default)
    {
        IdentityAuthResultDto? result;

        try
        {
            result = await client.V1.Identity.Login.PostAsync(
                new IdentityLoginDto { Nameid = username, Password = password },
                cancellationToken: cancellationToken);
        }
        catch (UnauthorizedApiException)
        {
            return LoginResult.Failed("Incorrect username or password.");
        }
        catch (TooManyRequestsApiException ex)
        {
            var wait = ex.RetryAfter is { } retry
                ? $" Try again in {Math.Ceiling(retry.TotalSeconds)} seconds."
                : string.Empty;

            return LoginResult.Failed($"Too many sign-in attempts.{wait}");
        }
        catch (FargoApiException)
        {
            return LoginResult.Failed("Sign-in failed. Please try again.");
        }
        catch (HttpRequestException)
        {
            return LoginResult.Failed("The Fargo server is unavailable. Please try again.");
        }

        if (result is not { AccessToken: { Length: > 0 } accessToken, RefreshToken: { Length: > 0 } refreshToken, ExpiresAt: { } expiresAt })
        {
            return LoginResult.Failed("Sign-in failed. Please try again.");
        }

        var ticket = Guid.NewGuid().ToString("N");

        await sessions.StoreTicketAsync(ticket, new AuthTokens(accessToken, refreshToken, expiresAt), cancellationToken);

        return LoginResult.Ok(ticket);
    }
}

/// <summary>
/// The outcome of a login attempt: on success a one-time ticket for the sign-in
/// endpoint, otherwise a message to show the user.
/// </summary>
public sealed record LoginResult(bool Success, string? Ticket, string? Error)
{
    public static LoginResult Ok(string ticket) => new(true, ticket, null);

    public static LoginResult Failed(string error) => new(false, null, error);
}

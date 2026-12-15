using Fargo.Web.Resources;
using Microsoft.Extensions.Localization;
using Fargo.Client;
using Fargo.Client.Authentication;
using Fargo.Client.ErrorHandling;
using Fargo.Client.Models;

namespace Fargo.Web.Authentication;

/// <summary>
/// Validates credentials against the Fargo API and parks the issued tokens under
/// a one-time ticket the sign-in endpoint redeems to write the auth cookie.
/// </summary>
public sealed class FargoLoginService(FargoApiClient client, TokenSessionStore sessions, IStringLocalizer<PageText> text)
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
            return LoginResult.Failed(text["Login_Incorrect"]);
        }
        catch (TooManyRequestsApiException ex)
        {
            return LoginResult.Failed(ex.RetryAfter is { } retry
                ? text["Login_TooManyWait", Math.Ceiling(retry.TotalSeconds)]
                : text["Login_TooMany"]);
        }
        catch (FargoApiException)
        {
            return LoginResult.Failed(text["Login_Failed"]);
        }
        catch (HttpRequestException)
        {
            return LoginResult.Failed(text["Login_Unavailable"]);
        }

        if (result is not { AccessToken: { Length: > 0 } accessToken, RefreshToken: { Length: > 0 } refreshToken, ExpiresAt: { } expiresAt })
        {
            return LoginResult.Failed(text["Login_Failed"]);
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

using Fargo.Client;
using Fargo.Client.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;

namespace Fargo.Web.Authentication;

/// <summary>
/// HTTP endpoints that write and clear the auth cookie. They run in a plain
/// request (not a Blazor circuit), the only place the cookie can be set.
/// </summary>
public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/account");

        group.MapGet("/signin", SignInAsync);

        group.MapGet("/signout", SignOutAsync);

        return app;
    }

    private static async Task<IResult> SignInAsync(
        string ticket,
        string? returnUrl,
        HttpContext http,
        TokenSessionStore sessions,
        CancellationToken cancellationToken)
    {
        var tokens = await sessions.RedeemTicketAsync(ticket, cancellationToken);

        if (tokens is null)
        {
            return Results.Redirect("/login?error=expired");
        }

        var sessionId = Guid.NewGuid().ToString("N");

        await sessions.SaveSessionAsync(sessionId, tokens, cancellationToken);

        var claims = new List<Claim>(JwtPayloadReader.ReadClaims(tokens.AccessToken))
        {
            new(AuthConstants.SessionIdClaim, sessionId)
        };

        // The Fargo JWT writes the username as "unique_name" and roles as "role".
        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme,
            nameType: "unique_name",
            roleType: "role");

        await http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                IsPersistent = false,
                ExpiresUtc = DateTimeOffset.UtcNow.Add(AuthConstants.SessionLifetime)
            });

        return Results.Redirect(SafeReturnUrl(returnUrl));
    }

    private static async Task<IResult> SignOutAsync(
        HttpContext http,
        TokenSessionStore sessions,
        FargoApiClient client,
        CancellationToken cancellationToken)
    {
        var sessionId = http.User.FindFirstValue(AuthConstants.SessionIdClaim);

        if (sessionId is not null)
        {
            var tokens = await sessions.GetSessionAsync(sessionId, cancellationToken);

            // Best effort: revoke the refresh token server-side. A failure here
            // must not stop the local sign-out.
            if (tokens is not null)
            {
                try
                {
                    await client.V1.Identity.Logout.PostAsync(
                        new IdentityLogOutDto { RefreshToken = tokens.RefreshToken },
                        cancellationToken: cancellationToken);
                }
                catch (Exception)
                {
                    // Ignore: the session is cleared locally regardless.
                }
            }

            await sessions.RemoveSessionAsync(sessionId, cancellationToken);
        }

        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        return Results.Redirect("/login");
    }

    /// <summary>
    /// Allows only a local, same-site path so a crafted <c>returnUrl</c> cannot redirect off site.
    /// </summary>
    private static string SafeReturnUrl(string? returnUrl)
        => !string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//")
            ? returnUrl
            : "/";
}

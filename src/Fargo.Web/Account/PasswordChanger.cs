using Fargo.Client;
using Fargo.Client.ErrorHandling;
using Fargo.Client.Models;

namespace Fargo.Web.Account;

/// <summary>
/// Sends a password change to <c>PUT /v1/identity/password</c> and sorts what comes back.
/// </summary>
/// <remarks>
/// The endpoint needs no sign-in: it checks the current password itself. A signed-in session and the page that
/// renews an expired password both use it, each with its own client.
/// </remarks>
public static class PasswordChanger
{
    // The API answers a wrong current password with 401, like an expired token, but names it.
    private const string InvalidCredentialsCode = "Identity.InvalidCredentials";

    /// <exception cref="UnauthorizedApiException">The session behind <paramref name="client"/> expired.</exception>
    public static async Task<PasswordChangeResult> ChangeAsync(
        FargoApiClient client,
        string username,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await client.V1.Identity.Password.PutAsync(
                new IdentityPasswordUpdateDto
                {
                    Nameid = username,
                    CurrentPassword = currentPassword,
                    NewPassword = newPassword
                },
                cancellationToken: cancellationToken);

            return new PasswordChangeResult(PasswordChangeOutcome.Changed);
        }
        catch (UnauthorizedApiException ex) when (ex.Problem?.ErrorCode == InvalidCredentialsCode)
        {
            return new PasswordChangeResult(PasswordChangeOutcome.WrongCurrentPassword, ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or FargoApiException and not UnauthorizedApiException)
        {
            return new PasswordChangeResult(PasswordChangeOutcome.Rejected, ex);
        }
    }
}

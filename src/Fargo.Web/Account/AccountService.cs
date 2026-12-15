using Fargo.Client.ErrorHandling;
using Fargo.Client.Models;
using Fargo.Web.Authentication;

namespace Fargo.Web.Account;

/// <summary>
/// Reads and changes the account of the signed-in user and hides the generated client types from the components.
/// </summary>
/// <remarks>
/// An expired session propagates as <see cref="UnauthorizedApiException"/>. A changed password revokes the session
/// of the user, so the caller signs out afterwards.
/// </remarks>
public sealed class AccountService(CurrentUserApi api, UserAccessService access)
{
    private const string InvalidCredentialsTitle = "Invalid credentials.";

    /// <returns><see langword="null"/> when the API has no user for the session.</returns>
    public async Task<UserProfile?> GetProfileAsync(CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var me = await client.V1.Identity.Me.GetAsync(cancellationToken: cancellationToken);

        if (me?.Guid is not { } guid)
        {
            return null;
        }

        var user = await access.GetAsync(cancellationToken);

        return new UserProfile(
            guid,
            me.Nameid ?? string.Empty,
            me.FirstName,
            me.LastName,
            me.Description,
            me.IsAdmin ?? false,
            me.PasswordChangeRequiredAt,
            user.Permissions.Count,
            user.Partitions.Count);
    }

    public async Task<PasswordChangeResult> ChangePasswordAsync(
        string username, string currentPassword, string newPassword, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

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
        catch (UnauthorizedApiException ex) when (ex.Problem?.Title == InvalidCredentialsTitle)
        {
            // The API answers a wrong current password with 401, like an expired token, but names it.
            return new PasswordChangeResult(PasswordChangeOutcome.WrongCurrentPassword);
        }
        catch (BadRequestApiException ex)
        {
            var errors = ex.Problem?.GetValidationErrors();

            return new PasswordChangeResult(
                PasswordChangeOutcome.Rejected, errors is { Count: > 0 } ? errors : null, ex.Message);
        }
        catch (Exception ex) when (ex is HttpRequestException or FargoApiException and not UnauthorizedApiException)
        {
            return new PasswordChangeResult(PasswordChangeOutcome.Rejected, null, ex.Message);
        }
    }
}

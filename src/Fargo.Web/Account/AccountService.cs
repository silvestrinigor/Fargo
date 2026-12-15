using Fargo.Client;
using Fargo.Client.ErrorHandling;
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
        => await PasswordChanger.ChangeAsync(
            await api.GetClientAsync(), username, currentPassword, newPassword, cancellationToken);
}

/// <summary>
/// Renews the password of a user who cannot sign in because it expired, so no session exists.
/// </summary>
/// <remarks>
/// It uses the process-wide client, which carries no user: the same one that signs users in.
/// </remarks>
public sealed class PasswordRenewalService(FargoApiClient client)
{
    public Task<PasswordChangeResult> RenewAsync(
        string username, string currentPassword, string newPassword, CancellationToken cancellationToken = default)
        => PasswordChanger.ChangeAsync(client, username, currentPassword, newPassword, cancellationToken);
}

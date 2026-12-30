using Fargo.Client;
using Fargo.Client.Models;

namespace Fargo.WorkflowTest;

/// <summary>
/// Exercises the user-account lifecycle that <see cref="IdentityScenario"/> does
/// not cover: dynamic group membership and its effect on what the user may do,
/// an admin password reset followed by the user's own password change,
/// password-expiration set/clear, and deactivation/reactivation gating login.
///
/// The scenario runs as the admin (<paramref name="admin"/>) to manage the user,
/// and logs in AS the user (via <paramref name="clientBuilder"/>) to prove the
/// effect of each change.
/// </summary>
internal sealed class UserAccountLifecycleScenario(
    FargoApiClient admin,
    FargoClientBuilder clientBuilder,
    WorkflowOptions options,
    string runTag,
    Check check)
{
    // New passwords used by the reset/change flow. Each satisfies the server's
    // default password policy (upper, lower, digit, symbol, length).
    private const string ResetPassword = "WorkflowReset1@";
    private const string ChangedPassword = "WorkflowChanged2@";

    private readonly FargoApiClient _admin = admin;
    private readonly FargoClientBuilder _clientBuilder = clientBuilder;
    private readonly WorkflowOptions _options = options;
    private readonly string _tag = runTag;
    private readonly Check _check = check;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var zone = await _admin.V1.Partitions.PostAsync(
            new PartitionCreateDto { Name = N("life-zone"), Description = "Zone for the user-lifecycle scenario." },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create the lifecycle zone partition.");

        var group = await CreateInventoryGroupAsync(zone, cancellationToken);
        var user = await CreateUserAsync(cancellationToken);

        await VerifyGroupMembershipEffectAsync(user, group, zone, cancellationToken);

        await VerifyPasswordResetAndChangeAsync(user, cancellationToken);

        await VerifyPasswordExpirationAsync(user, cancellationToken);

        await VerifyDeactivationGatesLoginAsync(user, cancellationToken);

        await CleanUpAsync(user.Guid, group, zone, cancellationToken);
    }

    private async Task<Guid> CreateInventoryGroupAsync(Guid zone, CancellationToken cancellationToken)
    {
        var group = await _admin.V1.UserGroups.PostAsync(
            new UserGroupCreateDto
            {
                Nameid = N("life-operators"),
                Description = "Grants article/item work within the lifecycle zone.",
                IsActive = true,
                PermissionsToAdd =
                [
                    ActionTypes.CreateArticle, ActionTypes.ReadArticle,
                    ActionTypes.CreateItem, ActionTypes.ReadItem, ActionTypes.ReadPartition,
                ],
                PartitionAccessesToAdd = [zone],
            },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create the lifecycle group.");

        return group;
    }

    private async Task<CreatedUser> CreateUserAsync(CancellationToken cancellationToken)
    {
        Log.Step("User lifecycle: creating a user and clearing its first-login password change");

        var nameid = N("life-user");

        var guid = await _admin.V1.Users.PostAsync(
            new UserCreateDto
            {
                Nameid = nameid,
                FirstName = "Lee",
                LastName = "Lifecycle",
                Description = "User created by the lifecycle workflow test.",
                IsActive = true,
                Authentication = new UserAuthenticationCreateDto
                {
                    Password = _options.NewUserPassword,
                    DefaultPasswordExpirationPeriod = "365.00:00:00",
                },
            },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create the lifecycle user.");

        Log.Success($"User {nameid} {Short(guid)}");

        // Clear the mandatory first-login change so the initial password works.
        await ChangePasswordAsync(nameid, _options.NewUserPassword, _options.NewUserPassword, cancellationToken);

        return new CreatedUser(guid, nameid);
    }

    private async Task VerifyGroupMembershipEffectAsync(
        CreatedUser user, Guid group, Guid zone, CancellationToken cancellationToken)
    {
        Log.Step($"User lifecycle: adding '{user.Nameid}' to a group opens access, removing it closes access again");

        // Before joining the group the user has no write permissions.
        var before = await _clientBuilder.CreateAuthenticatedClientAsync(
            user.Nameid, _options.NewUserPassword, cancellationToken);
        await _check.DeniedAsync("user creates an article before joining the group", () =>
            before.V1.Articles.PostAsync(
                new ArticleCreateDto { Name = N("life-early"), PartitionsToAdd = [zone] },
                cancellationToken: cancellationToken),
            401, 403);

        await _check.AllowedAsync("admin adds the user to the group", () =>
            _admin.V1.Users[user.Guid].UserGroups.PutAsync(
                new UserGroupsChangeDto { UserGroupsToAdd = [group] },
                cancellationToken: cancellationToken));

        // The resolved-authorization view now reports the inherited permissions.
        var resolved = await _admin.V1.Users[user.Guid].ResolvedAuthorization
            .GetAsync(cancellationToken: cancellationToken);
        _check.Equal(user.Guid, resolved?.UserGuid, "resolved-authorization is returned for the user");
        _check.That(
            resolved?.Permissions?.Any(p => p.Permission == ActionTypes.CreateItem) == true,
            "resolved-authorization lists the inherited CreateItem permission");

        var member = await _clientBuilder.CreateAuthenticatedClientAsync(
            user.Nameid, _options.NewUserPassword, cancellationToken);

        Guid createdArticle = Guid.Empty;
        await _check.AllowedAsync("member creates an article in the zone", async () =>
        {
            createdArticle = await member.V1.Articles.PostAsync(
                new ArticleCreateDto { Name = N("life-widget"), PartitionsToAdd = [zone] },
                cancellationToken: cancellationToken) ?? Guid.Empty;
        });

        await _check.AllowedAsync("member creates an item of that article in the zone", () =>
            member.V1.Items.PostAsync(
                new ItemCreateDto { ArticleGuid = createdArticle, PartitionsToAdd = [zone] },
                cancellationToken: cancellationToken));

        await _check.AllowedAsync("admin removes the user from the group", () =>
            _admin.V1.Users[user.Guid].UserGroups.PutAsync(
                new UserGroupsChangeDto { UserGroupsToRemove = [group] },
                cancellationToken: cancellationToken));

        var removed = await _clientBuilder.CreateAuthenticatedClientAsync(
            user.Nameid, _options.NewUserPassword, cancellationToken);
        await _check.DeniedAsync("user creates an article after leaving the group", () =>
            removed.V1.Articles.PostAsync(
                new ArticleCreateDto { Name = N("life-late"), PartitionsToAdd = [zone] },
                cancellationToken: cancellationToken),
            401, 403);
    }

    private async Task VerifyPasswordResetAndChangeAsync(CreatedUser user, CancellationToken cancellationToken)
    {
        Log.Step($"User lifecycle: admin resets '{user.Nameid}' password, then the user changes it");

        // Admin sets a new password and requires a change at next sign-in.
        await _check.AllowedAsync("admin resets the user's password", () =>
            _admin.V1.Users[user.Guid].Password.PutAsync(
                new PasswordResetDto { Password = ResetPassword },
                cancellationToken: cancellationToken));

        // The previous password no longer authenticates.
        await _check.DeniedAsync("login with the pre-reset password is rejected", () =>
            _clientBuilder.CreateAuthenticatedClientAsync(
                user.Nameid, _options.NewUserPassword, cancellationToken),
            401, 403);

        // The user changes the reset password to one of its own, clearing the
        // mandatory-change flag.
        await _check.AllowedAsync("user changes the reset password to a new one", () =>
            ChangePasswordAsync(user.Nameid, ResetPassword, ChangedPassword, cancellationToken));

        await _check.AllowedAsync("login with the changed password succeeds", async () =>
        {
            var client = await _clientBuilder.CreateAuthenticatedClientAsync(
                user.Nameid, ChangedPassword, cancellationToken);
            await client.V1.Identity.Me.GetAsync(cancellationToken: cancellationToken);
        });
    }

    private async Task VerifyPasswordExpirationAsync(CreatedUser user, CancellationToken cancellationToken)
    {
        Log.Step($"User lifecycle: setting and clearing the default password expiration for '{user.Nameid}'");

        await _check.AllowedAsync("admin sets a default password-expiration period", () =>
            _admin.V1.Users[user.Guid].PasswordExpiration.PutAsync(
                new PasswordExpirationDto { ExpirationPeriod = "30.00:00:00" },
                cancellationToken: cancellationToken));

        await _check.AllowedAsync("admin clears the default password-expiration period", () =>
            _admin.V1.Users[user.Guid].PasswordExpiration.DeleteAsync(cancellationToken: cancellationToken));
    }

    private async Task VerifyDeactivationGatesLoginAsync(CreatedUser user, CancellationToken cancellationToken)
    {
        Log.Step($"User lifecycle: deactivating '{user.Nameid}' blocks login; reactivating restores it");

        await _check.AllowedAsync("admin deactivates the user", () =>
            _admin.V1.Users[user.Guid].IsActive.PutAsync(
                new ActiveStateDto { IsActive = false },
                cancellationToken: cancellationToken));

        await _check.DeniedAsync("a deactivated user cannot log in", () =>
            _clientBuilder.CreateAuthenticatedClientAsync(user.Nameid, ChangedPassword, cancellationToken),
            401, 403);

        await _check.AllowedAsync("admin reactivates the user", () =>
            _admin.V1.Users[user.Guid].IsActive.PutAsync(
                new ActiveStateDto { IsActive = true },
                cancellationToken: cancellationToken));

        await _check.AllowedAsync("a reactivated user can log in again", async () =>
        {
            var client = await _clientBuilder.CreateAuthenticatedClientAsync(
                user.Nameid, ChangedPassword, cancellationToken);
            await client.V1.Identity.Me.GetAsync(cancellationToken: cancellationToken);
        });
    }

    private async Task CleanUpAsync(Guid userGuid, Guid group, Guid zone, CancellationToken cancellationToken)
    {
        Log.Step("User lifecycle: cleaning up the user, group and partition");

        await _check.AllowedAsync("admin deletes the lifecycle user", () =>
            _admin.V1.Users[userGuid].DeleteAsync(cancellationToken: cancellationToken));

        await _check.AllowedAsync("admin deletes the lifecycle group", () =>
            _admin.V1.UserGroups[group].DeleteAsync(cancellationToken: cancellationToken));

        await _check.AllowedAsync("admin deletes the lifecycle zone", () =>
            _admin.V1.Partitions[zone].DeleteAsync(cancellationToken: cancellationToken));
    }

    private Task ChangePasswordAsync(
        string nameid, string currentPassword, string newPassword, CancellationToken cancellationToken) =>
        _admin.V1.Identity.Password.PutAsync(
            new IdentityPasswordUpdateDto
            {
                Nameid = nameid,
                CurrentPassword = currentPassword,
                NewPassword = newPassword,
            },
            cancellationToken: cancellationToken);

    private string N(string baseName) => $"{baseName}-{_tag}";

    private static string Short(Guid guid) => guid.ToString("N")[..8];

    private sealed record CreatedUser(Guid Guid, string Nameid);
}

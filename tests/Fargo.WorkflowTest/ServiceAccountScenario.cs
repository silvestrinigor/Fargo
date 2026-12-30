using Fargo.Client;
using Fargo.Client.Models;

namespace Fargo.WorkflowTest;

/// <summary>
/// Exercises the service-account account system end to end: create an account
/// with scoped permissions and partition access, authenticate as it with its
/// client credentials, prove the permission gate on an allowed and a denied
/// operation, rotate its secret (invalidating the old one), deactivate it and
/// delete it.
///
/// The scenario runs as the admin (<paramref name="admin"/>) to manage the
/// account, and exchanges the account's client credentials for a service token
/// (via <paramref name="clientBuilder"/>) to act AS the service account.
/// </summary>
internal sealed class ServiceAccountScenario(
    FargoApiClient admin,
    FargoClientBuilder clientBuilder,
    string runTag,
    Check check)
{
    private readonly FargoApiClient _admin = admin;
    private readonly FargoClientBuilder _clientBuilder = clientBuilder;
    private readonly string _tag = runTag;
    private readonly Check _check = check;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var zone = await CreatePartitionAsync(cancellationToken);

        // An article the service account may read once it has access to the zone.
        var article = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto { Name = N("svc-widget"), PartitionsToAdd = [zone] },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create the service-account test article.");

        var created = await CreateServiceAccountAsync(zone, cancellationToken);

        await VerifyPermissionGateAsync(created, article, zone, cancellationToken);

        await VerifySecretRotationAsync(created, cancellationToken);

        await VerifyDeactivationAndDeleteAsync(created, cancellationToken);

        // Clean up the fixtures the admin created for the scenario.
        await _check.AllowedAsync("admin deletes the service-account test article", () =>
            _admin.V1.Articles[article].DeleteAsync(cancellationToken: cancellationToken));

        await _check.AllowedAsync("admin deletes the service-account zone partition", () =>
            _admin.V1.Partitions[zone].DeleteAsync(cancellationToken: cancellationToken));
    }

    private async Task<Guid> CreatePartitionAsync(CancellationToken cancellationToken)
    {
        Log.Step("Service accounts: creating a zone partition for the account to operate in");

        var zone = await _admin.V1.Partitions.PostAsync(
            new PartitionCreateDto { Name = N("svc-zone"), Description = "Partition scoped to the service account." },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create the service-account zone partition.");

        Log.Success($"Zone {Short(zone)}");
        return zone;
    }

    private async Task<CreatedServiceAccount> CreateServiceAccountAsync(Guid zone, CancellationToken cancellationToken)
    {
        Log.Step("Service accounts: creating an account with ReadArticle and zone access");

        var clientId = N("svc-reader");

        // Start with read-only article access; CreateArticle is granted later to
        // show the permission gate opening for the same principal.
        var created = await _admin.V1.ServiceAccounts.PostAsync(
            new ServiceAccountCreateDto
            {
                ClientId = clientId,
                Description = "Service account created by the workflow test.",
                IsActive = true,
                PermissionsToAdd = [ActionTypes.ReadArticle],
                PartitionsToAdd = [zone],
                PartitionAccessesToAdd = [zone],
            },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create the service account.");

        _check.That(!string.IsNullOrWhiteSpace(created.ClientSecret), "service account creation returns a client secret");
        _check.That(created.Guid is not null && created.Guid != Guid.Empty, "service account creation returns a guid");

        var guid = created.Guid!.Value;
        Log.Success($"Service account {clientId} {Short(guid)}");

        // The read endpoint never exposes the secret and reflects what we set.
        var dto = await _admin.V1.ServiceAccounts[guid].GetAsync(cancellationToken: cancellationToken);
        _check.Equal(clientId, dto?.ClientId, "service account read-back has the expected client id");
        _check.Equal(true, dto?.IsActive, "service account is active on creation");
        _check.That(
            dto?.Permissions?.Contains(ActionTypes.ReadArticle) == true,
            "service account has ReadArticle after creation");

        return new CreatedServiceAccount(guid, created.ClientId!, created.ClientSecret!);
    }

    private async Task VerifyPermissionGateAsync(
        CreatedServiceAccount account, Guid article, Guid zone, CancellationToken cancellationToken)
    {
        Log.Step($"Service accounts: authenticating AS '{account.ClientId}' and checking the permission gate");

        var client = await _clientBuilder.CreateServiceAccountClientAsync(
            account.ClientId, account.ClientSecret, cancellationToken);

        // ReadArticle + zone access: reading the zone's article is allowed.
        await _check.AllowedAsync("service account reads an article in its zone", () =>
            client.V1.Articles[article].GetAsync(cancellationToken: cancellationToken));

        // It lacks CreateArticle, so creating one is denied.
        await _check.DeniedAsync("service account creates an article (lacks CreateArticle)", () =>
            client.V1.Articles.PostAsync(
                new ArticleCreateDto { Name = N("svc-denied"), PartitionsToAdd = [zone] },
                cancellationToken: cancellationToken),
            401, 403);

        // Grant CreateArticle, then a freshly issued token carries the new permission.
        await _check.AllowedAsync("admin grants CreateArticle to the service account", () =>
            _admin.V1.ServiceAccounts[account.Guid].Permissions.PutAsync(
                new PermissionsChangeDto { PermissionsToGrant = [ActionTypes.CreateArticle] },
                cancellationToken: cancellationToken));

        var elevated = await _clientBuilder.CreateServiceAccountClientAsync(
            account.ClientId, account.ClientSecret, cancellationToken);

        await _check.AllowedAsync("service account creates an article after the grant", async () =>
        {
            var guid = await elevated.V1.Articles.PostAsync(
                new ArticleCreateDto { Name = N("svc-allowed"), PartitionsToAdd = [zone] },
                cancellationToken: cancellationToken);

            if (guid is { } created)
            {
                await _admin.V1.Articles[created].DeleteAsync(cancellationToken: cancellationToken);
            }
        });
    }

    private async Task VerifySecretRotationAsync(CreatedServiceAccount account, CancellationToken cancellationToken)
    {
        Log.Step("Service accounts: rotating the secret invalidates the old credentials");

        var rotated = await _admin.V1.ServiceAccounts[account.Guid].RotateSecret
            .PostAsync(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Rotating the service-account secret returned no result.");

        _check.That(!string.IsNullOrWhiteSpace(rotated.ClientSecret), "rotation returns a new client secret");
        _check.That(rotated.ClientSecret != account.ClientSecret, "the rotated secret differs from the original");

        // The old secret no longer authenticates.
        await _check.DeniedAsync("service token exchange with the old secret is rejected", () =>
            _admin.V1.Identity.ServiceToken.PostAsync(
                new ServiceTokenRequestDto { ClientId = account.ClientId, ClientSecret = account.ClientSecret },
                cancellationToken: cancellationToken),
            401, 403);

        // The new secret does.
        await _check.AllowedAsync("service token exchange with the new secret succeeds", () =>
            _admin.V1.Identity.ServiceToken.PostAsync(
                new ServiceTokenRequestDto { ClientId = account.ClientId, ClientSecret = rotated.ClientSecret! },
                cancellationToken: cancellationToken));

        account.ClientSecret = rotated.ClientSecret!;
    }

    private async Task VerifyDeactivationAndDeleteAsync(CreatedServiceAccount account, CancellationToken cancellationToken)
    {
        Log.Step("Service accounts: deactivating blocks token exchange; deleting removes the account");

        await _check.AllowedAsync("admin deactivates the service account", () =>
            _admin.V1.ServiceAccounts[account.Guid].IsActive.PutAsync(
                new ActiveStateDto { IsActive = false },
                cancellationToken: cancellationToken));

        await _check.DeniedAsync("a deactivated service account cannot exchange a token", () =>
            _admin.V1.Identity.ServiceToken.PostAsync(
                new ServiceTokenRequestDto { ClientId = account.ClientId, ClientSecret = account.ClientSecret },
                cancellationToken: cancellationToken),
            401, 403);

        await _check.AllowedAsync("admin deletes the service account", () =>
            _admin.V1.ServiceAccounts[account.Guid].DeleteAsync(cancellationToken: cancellationToken));

        // After deletion the account is gone from the read endpoint.
        await _check.DeniedAsync("the deleted service account can no longer be read", () =>
            _admin.V1.ServiceAccounts[account.Guid].GetAsync(cancellationToken: cancellationToken),
            404);
    }

    private string N(string baseName) => $"{baseName}-{_tag}";

    private static string Short(Guid guid) => guid.ToString("N")[..8];

    private sealed class CreatedServiceAccount(Guid guid, string clientId, string clientSecret)
    {
        public Guid Guid { get; } = guid;
        public string ClientId { get; } = clientId;

        /// <summary>The current secret; updated in place when the account's secret is rotated.</summary>
        public string ClientSecret { get; set; } = clientSecret;
    }
}

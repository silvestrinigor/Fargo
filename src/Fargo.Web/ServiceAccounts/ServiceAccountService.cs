using Fargo.Client.ErrorHandling;
using Fargo.Client.Models;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Fargo.Web.Users;

namespace Fargo.Web.ServiceAccounts;

/// <summary>
/// Reads and changes service accounts for the signed-in user and hides the generated client types from the components.
/// </summary>
/// <remarks>
/// API errors propagate as <see cref="FargoApiException"/>. A client secret is returned to the caller once and never
/// kept or logged here.
/// </remarks>
public sealed class ServiceAccountService(CurrentUserApi api, NameResolver nameResolver)
{
    /// <summary>One page of a service account's history, newest first.</summary>
    public async Task<HistoryPage> GetHistoryAsync(
        Guid serviceAccountGuid, int page, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var result = await client.V1.ServiceAccountEvents.GetAsync(request =>
        {
            request.QueryParameters.ServiceAccountGuid = serviceAccountGuid;
            request.QueryParameters.Sort = "-occurredat";
            request.QueryParameters.Page = page;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        var entries = (result?.Items ?? [])
            .Where(e => e.Guid.HasValue)
            .Select(e => new HistoryEntry(e.Guid!.Value, e.EventType ?? 0, e.OccurredAt, e.ActorGuid))
            .ToList();

        return new HistoryPage(entries, result?.TotalCount ?? entries.Count, result?.HasNextPage ?? false);
    }

    /// <summary>
    /// Every service account the user can see, read page by page. The API has no search for them, so the list
    /// searches in the browser.
    /// </summary>
    public async Task<IReadOnlyList<ServiceAccountListItem>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        var result = new List<ServiceAccountListItem>();

        for (var page = 1; ; page++)
        {
            var current = page;

            var response = await client.V1.ServiceAccounts.GetAsync(request =>
            {
                request.QueryParameters.Page = current;
                request.QueryParameters.Limit = UserService.PageSize;
            }, cancellationToken);

            result.AddRange((response?.Items ?? [])
                .Where(a => a.Guid.HasValue)
                .Select(a => new ServiceAccountListItem(a.Guid!.Value, a.ClientId ?? string.Empty, Blank(a.Description), a.IsActive ?? true)));

            if (response?.HasNextPage != true)
            {
                return result.OrderBy(a => a.ClientId, StringComparer.CurrentCultureIgnoreCase).ToList();
            }
        }
    }

    /// <returns><see langword="null"/> when the account does not exist or the user cannot see it.</returns>
    public async Task<ServiceAccountDetails?> GetAsync(Guid guid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        ServiceAccountDto? dto;

        try
        {
            dto = await client.V1.ServiceAccounts[guid].GetAsync(cancellationToken: cancellationToken);
        }
        catch (NotFoundApiException)
        {
            return null;
        }

        if (dto is null)
        {
            return null;
        }

        var authorization = new UserAuthorizationView(
            [.. (dto.PermissionRules ?? []).Where(x => x.Permission.HasValue).Select(x =>
            {
                var state = x.Deny is true ? AuthorizationStateView.Denied : AuthorizationStateView.Granted;
                return new PermissionAuthorizationView(x.Permission!.Value, state, state, false);
            })],
            []);
        var permissions = (dto.PermissionRules ?? [])
            .Where(x => x.Permission.HasValue && x.Deny is not true)
            .Select(x => x.Permission)
            .ToList();

        return new ServiceAccountDetails(
            guid,
            dto.ClientId ?? string.Empty,
            Blank(dto.Description),
            dto.IsActive ?? true,
            UserService.Access(permissions, dto.PartitionGuids, dto.PartitionAccessGuids),
            authorization);
    }

    /// <summary>
    /// A copy of <paramref name="account"/> with the names of its partitions.
    /// </summary>
    public async Task<ServiceAccountDetails> ResolveNamesAsync(ServiceAccountDetails account, CancellationToken cancellationToken = default)
    {
        var access = account.Access;
        var names = await nameResolver.PartitionsAsync(access.Partitions.Concat(access.PartitionAccesses).Select(p => p.Guid), cancellationToken);

        return account with
        {
            Access = new ActorAccessModel
            {
                Permissions = [.. access.Permissions],
                Partitions = UserService.Named(access.Partitions, names),
                PartitionAccesses = UserService.Named(access.PartitionAccesses, names)
            }
        };
    }

    public async Task<ServiceAccountCredentials> CreateAsync(ServiceAccountCreateModel model, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var created = await client.V1.ServiceAccounts.PostAsync(
            new ServiceAccountCreateDto
            {
                ClientId = model.ClientId.Trim(),
                Description = Blank(model.Description?.Trim()),
                PartitionsToAdd = model.Partitions.Select(p => (Guid?)p.Guid).ToList()
            },
            cancellationToken: cancellationToken);

        return Credentials(created);
    }

    /// <summary>
    /// Replaces the secret. The old one stops working at once.
    /// </summary>
    public async Task<ServiceAccountCredentials> RotateSecretAsync(Guid guid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        return Credentials(await client.V1.ServiceAccounts[guid].RotateSecret.PostAsync(cancellationToken: cancellationToken));
    }

    /// <summary>
    /// Sends the changes of one topic: one request.
    /// </summary>
    public async Task SaveAsync(Guid guid, ServiceAccountChanges changes, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        var account = client.V1.ServiceAccounts[guid];

        if (changes.Fields is { } fields)
        {
            await account.PatchAsync(fields, cancellationToken: cancellationToken);
        }

        if (changes.Permissions is { } permissions)
        {
            await account.Permissions.PutAsync(permissions, cancellationToken: cancellationToken);
        }

        if (changes.Partitions is { } partitions)
        {
            await account.Partitions.PutAsync(partitions, cancellationToken: cancellationToken);
        }
    }

    public async Task SetActiveAsync(Guid guid, bool isActive, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.ServiceAccounts[guid].IsActive.PutAsync(new ActiveStateDto { IsActive = isActive }, cancellationToken: cancellationToken);
    }

    public async Task DeleteAsync(Guid guid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.ServiceAccounts[guid].DeleteAsync(cancellationToken: cancellationToken);
    }

    private static ServiceAccountCredentials Credentials(ServiceAccountCreatedDto? dto)
        => dto is { Guid: { } guid, ClientId: { } clientId, ClientSecret: { } secret }
            ? new ServiceAccountCredentials(guid, clientId, secret)
            : throw new InvalidOperationException("The API did not return the credentials of the service account.");

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;
}

using Fargo.Client.ErrorHandling;
using Microsoft.Extensions.Caching.Memory;

namespace Fargo.Web.Authentication;

/// <summary>
/// What the signed-in user may do, as the API reports it.
/// </summary>
public sealed record UserAccess(IReadOnlySet<int> Permissions, IReadOnlySet<Guid> Partitions)
{
    public static readonly UserAccess None = new(new HashSet<int>(), new HashSet<Guid>());

    public bool Has(int permission) => Permissions.Contains(permission);

    public bool CanReadArticles => Has(FargoPermissions.ReadArticle);

    public bool CanCreateArticles => Has(FargoPermissions.CreateArticle);

    public bool CanDeleteArticles => Has(FargoPermissions.DeleteArticle);

    public bool CanEditArticles => Has(FargoPermissions.EditArticle);

    public bool CanActivateArticles => Has(FargoPermissions.ActivateArticle);

    public bool CanChangeArticlePartitions => Has(FargoPermissions.ChangeArticlePartitions);

    public bool CanReadPartitions => Has(FargoPermissions.ReadPartition);

    public bool CanReadItems => Has(FargoPermissions.ReadItem);

    public bool CanReadUsers => Has(FargoPermissions.ReadUser);

    public bool CanReadUserGroups => Has(FargoPermissions.ReadUserGroup);

    public bool CanReadServiceAccounts => Has(FargoPermissions.ReadServiceAccount);

    public bool CanReadSupplyOrders => Has(FargoPermissions.ReadSupplyOrders);

    /// <summary>Whether the user may read at least one kind of entity placed in a partition.</summary>
    public bool CanReadAnyPartitionEntity =>
        CanReadArticles || CanReadItems || CanReadUsers || CanReadUserGroups || CanReadServiceAccounts || CanReadSupplyOrders;

    public bool CanCreatePartitions => Has(FargoPermissions.CreatePartition);

    public bool CanEditPartitions => Has(FargoPermissions.EditPartition);

    public bool CanMovePartitions => Has(FargoPermissions.ChangePartitionParent);

    public bool CanDeletePartitions => Has(FargoPermissions.DeletePartition);

    /// <summary>Whether any topic of a partition can be edited, which decides if the Edit button shows.</summary>
    public bool CanEditAnyPartitionPart => CanEditPartitions || CanMovePartitions;

    /// <summary>
    /// Whether any topic of an article can be edited, which decides if the Edit button shows. Activation is its own
    /// action and does not count.
    /// </summary>
    public bool CanEditAnyArticlePart => CanEditArticles || CanChangeArticlePartitions;
}

/// <summary>
/// Permission numbers of the Fargo API (<c>ActionType</c>), which the API contract exposes as plain integers.
/// </summary>
public static class FargoPermissions
{
    public const int CreateArticle = 1;

    public const int DeleteArticle = 2;

    public const int EditArticle = 3;

    public const int ChangeArticlePartitions = 44;

    public const int ActivateArticle = 46;

    public const int ReadArticle = 48;

    public const int ReadItem = 49;

    public const int ReadUser = 50;

    public const int ReadUserGroup = 51;

    public const int ReadServiceAccount = 23;

    public const int ReadSupplyOrders = 30;

    public const int CreatePartition = 15;

    public const int DeletePartition = 16;

    public const int EditPartition = 17;

    public const int ChangePartitionParent = 42;

    public const int ReadPartition = 52;
}

/// <summary>
/// Reads the permissions and partitions of the signed-in user from <c>GET /v1/identity/access</c>.
/// </summary>
/// <remarks>
/// The answer is cached per session for a short time, so the navigation menu does not call the API on every page.
/// A permission change takes up to that long to show. The API enforces permissions regardless; this only decides
/// which options to offer.
/// </remarks>
public sealed class UserAccessService(CurrentUserApi api, IMemoryCache cache)
{
    public static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Drops the cached access of the session, so the next read asks the API. Call it after a change that adds or
    /// removes partitions the user can reach, such as creating or moving one.
    /// </summary>
    public async Task InvalidateAsync()
        => cache.Remove(CacheKey(await api.GetSessionIdAsync()));

    private static string CacheKey(string sessionId) => "fargo:access:" + sessionId;

    public async Task<UserAccess> GetAsync(CancellationToken cancellationToken = default)
    {
        var sessionId = await api.GetSessionIdAsync();

        var access = await cache.GetOrCreateAsync(CacheKey(sessionId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;

            var client = await api.GetClientAsync();

            var dto = await client.V1.Identity.Access.GetAsync(cancellationToken: cancellationToken);

            return new UserAccess(
                dto?.Permissions?.Where(p => p.HasValue).Select(p => p!.Value).ToHashSet() ?? [],
                dto?.Partitions?.Where(p => p.HasValue).Select(p => p!.Value).ToHashSet() ?? []);
        });

        return access ?? UserAccess.None;
    }
}
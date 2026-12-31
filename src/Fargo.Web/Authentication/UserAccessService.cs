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

    public bool CanCreateSupplyOrders => Has(FargoPermissions.CreateSupplyOrder);

    public bool CanEditSupplyOrders => Has(FargoPermissions.EditSupplyOrder);

    public bool CanPlaceSupplyOrders => Has(FargoPermissions.PlaceSupplyOrder);

    public bool CanReceiveSupplyOrders => Has(FargoPermissions.ReceiveSupplyOrder);

    public bool CanCancelSupplyOrders => Has(FargoPermissions.CancelSupplyOrder);

    public bool CanCloseSupplyOrders => Has(FargoPermissions.CloseSupplyOrder);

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

    public bool CanCreateUsers => Has(FargoPermissions.CreateUser);

    public bool CanEditUsers => Has(FargoPermissions.EditUser);

    public bool CanDeleteUsers => Has(FargoPermissions.DeleteUser);

    public bool CanActivateUsers => Has(FargoPermissions.ActivateUser);

    public bool CanChangeUserGroupMembers => Has(FargoPermissions.ChangeUserGroupMembers);

    public bool CanChangeUserPermissions => Has(FargoPermissions.ChangeUserPermissions);

    public bool CanChangeUserPartitions => Has(FargoPermissions.ChangeUserPartitions);

    public bool CanChangeUserPasswords => Has(FargoPermissions.ChangeAnotherUserPassword);

    /// <summary>Whether any topic of a user can be edited, which decides if the Edit button shows.</summary>
    public bool CanEditAnyUserPart =>
        CanEditUsers || CanChangeUserGroupMembers || CanChangeUserPermissions || CanChangeUserPartitions;

    public bool CanCreateUserGroups => Has(FargoPermissions.CreateUserGroup);

    public bool CanEditUserGroups => Has(FargoPermissions.EditUserGroup);

    public bool CanDeleteUserGroups => Has(FargoPermissions.DeleteUserGroup);

    public bool CanActivateUserGroups => Has(FargoPermissions.ActivateUserGroup);

    public bool CanChangeUserGroupParent => Has(FargoPermissions.ChangeUserGroupParent);

    public bool CanChangeUserGroupPermissions => Has(FargoPermissions.ChangeUserGroupPermissions);

    public bool CanChangeUserGroupPartitions => Has(FargoPermissions.ChangeUserGroupPartitions);

    /// <summary>Whether any topic of a user group can be edited, which decides if the Edit button shows.</summary>
    public bool CanEditAnyUserGroupPart =>
        CanEditUserGroups || CanChangeUserGroupParent || CanChangeUserGroupPermissions || CanChangeUserGroupPartitions;

    public bool CanCreateItems => Has(FargoPermissions.CreateItem);

    public bool CanDeleteItems => Has(FargoPermissions.DeleteItem);

    public bool CanMoveItems => Has(FargoPermissions.MoveItem);

    public bool CanMarkItemsLost => Has(FargoPermissions.MarkItemLost);

    public bool CanFixItems => Has(FargoPermissions.FixItem);

    public bool CanChangeItemPartitions => Has(FargoPermissions.ChangeItemPartitions);

    public bool CanEditItems => Has(FargoPermissions.EditItem);

    /// <summary>Whether any topic of an item can be edited, which decides if the Edit button shows.</summary>
    public bool CanEditAnyItemPart => CanEditItems || CanChangeItemPartitions;

    public bool CanAssembleKits => Has(FargoPermissions.AssembleArticle);

    public bool CanReadItemEvents => Has(FargoPermissions.ReadItemEvents);

    public bool CanReadArticleEvents => Has(FargoPermissions.ReadArticleEvents);

    public bool CanReadPartitionEvents => Has(FargoPermissions.ReadPartitionEvents);

    public bool CanReadUserEvents => Has(FargoPermissions.ReadUserEvents);

    public bool CanReadUserGroupEvents => Has(FargoPermissions.ReadUserGroupEvents);

    public bool CanReadServiceAccountEvents => Has(FargoPermissions.ReadServiceAccountEvents);

    public bool CanReadSystem => Has(FargoPermissions.ReadSystem);

    public bool CanReadAuditLogs => Has(FargoPermissions.ReadAuditLogs);

    public bool CanEditSystem => Has(FargoPermissions.EditSystem);

    public bool CanCreateServiceAccounts => Has(FargoPermissions.CreateServiceAccount);

    public bool CanEditServiceAccounts => Has(FargoPermissions.EditServiceAccount);

    public bool CanDeleteServiceAccounts => Has(FargoPermissions.DeleteServiceAccount);

    public bool CanActivateServiceAccounts => Has(FargoPermissions.ActivateServiceAccount);

    public bool CanRotateServiceAccountSecrets => Has(FargoPermissions.RotateServiceAccountSecret);

    public bool CanChangeServiceAccountPermissions => Has(FargoPermissions.ChangeServiceAccountPermissions);

    public bool CanChangeServiceAccountPartitions => Has(FargoPermissions.ChangeServiceAccountPartitions);

    /// <summary>Whether any topic of a service account can be edited, which decides if the Edit button shows.</summary>
    public bool CanEditAnyServiceAccountPart =>
        CanEditServiceAccounts || CanChangeServiceAccountPermissions || CanChangeServiceAccountPartitions;
}

/// <summary>
/// Permission numbers of the Fargo API (<c>ActionType</c>), which the API contract exposes as plain integers.
/// </summary>
public static class FargoPermissions
{
    public const int CreateArticle = 1;

    public const int EditArticle = 2;

    public const int DeleteArticle = 3;

    public const int ActivateArticle = 4;

    public const int ChangeArticlePartitions = 5;

    public const int ReadArticle = 6;

    public const int ReadArticleEvents = 7;

    public const int AssembleArticle = 8;

    public const int CreateItem = 101;

    public const int EditItem = 102;

    public const int DeleteItem = 103;

    public const int MoveItem = 104;

    public const int MarkItemLost = 105;

    public const int FixItem = 106;

    public const int ChangeItemPartitions = 107;

    public const int ReadItem = 108;

    public const int ReadItemEvents = 109;

    public const int CreateUser = 201;

    public const int EditUser = 202;

    public const int DeleteUser = 203;

    public const int ActivateUser = 204;

    public const int ChangeAnotherUserPassword = 205;

    public const int ChangeUserPermissions = 206;

    public const int ChangeUserPartitions = 207;

    public const int ReadUser = 208;

    public const int ReadUserEvents = 209;

    public const int CreateUserGroup = 301;

    public const int EditUserGroup = 302;

    public const int DeleteUserGroup = 303;

    public const int ActivateUserGroup = 304;

    public const int ChangeUserGroupMembers = 305;

    public const int ChangeUserGroupPermissions = 306;

    public const int ChangeUserGroupPartitions = 307;

    public const int ChangeUserGroupParent = 308;

    public const int ReadUserGroup = 309;

    public const int ReadUserGroupEvents = 310;

    public const int CreateServiceAccount = 401;

    public const int EditServiceAccount = 402;

    public const int DeleteServiceAccount = 403;

    public const int ActivateServiceAccount = 404;

    public const int RotateServiceAccountSecret = 405;

    public const int ChangeServiceAccountPermissions = 406;

    public const int ChangeServiceAccountPartitions = 407;

    public const int ReadServiceAccount = 408;

    public const int ReadServiceAccountEvents = 409;

    public const int CreateSupplyOrder = 501;

    public const int EditSupplyOrder = 502;

    public const int PlaceSupplyOrder = 503;

    public const int ReceiveSupplyOrder = 504;

    public const int CancelSupplyOrder = 505;

    public const int CloseSupplyOrder = 506;

    public const int ReadSupplyOrders = 507;

    public const int CreatePartition = 601;

    public const int EditPartition = 602;

    public const int DeletePartition = 603;

    public const int ChangePartitionParent = 604;

    public const int ReadPartition = 605;

    public const int ReadPartitionEvents = 606;

    public const int ReadSystem = 701;

    public const int EditSystem = 702;

    public const int ReadAuditLogs = 801;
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

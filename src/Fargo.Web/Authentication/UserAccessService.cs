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

    public bool CanAssembleKits => Has(FargoPermissions.AssembleArticle);

    public bool CanReadItemEvents => Has(FargoPermissions.ReadItemEvents);

    public bool CanReadArticleEvents => Has(FargoPermissions.ReadArticleEvents);

    public bool CanReadPartitionEvents => Has(FargoPermissions.ReadPartitionEvents);

    public bool CanReadUserEvents => Has(FargoPermissions.ReadUserEvents);

    public bool CanReadUserGroupEvents => Has(FargoPermissions.ReadUserGroupEvents);

    public bool CanReadServiceAccountEvents => Has(FargoPermissions.ReadServiceAccountEvents);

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

    public const int DeleteArticle = 2;

    public const int EditArticle = 3;

    public const int CreateItem = 4;

    public const int DeleteItem = 5;

    public const int EditItem = 6;

    public const int CreateUser = 7;

    public const int DeleteUser = 8;

    public const int EditUser = 9;

    public const int ChangeAnotherUserPassword = 10;

    public const int CreateUserGroup = 11;

    public const int DeleteUserGroup = 12;

    public const int EditUserGroup = 13;

    public const int ChangeUserGroupMembers = 14;

    public const int CreatePartition = 15;

    public const int DeletePartition = 16;

    public const int EditPartition = 17;

    public const int ReadAuditLogs = 18;

    public const int CreateServiceAccount = 20;

    public const int DeleteServiceAccount = 21;

    public const int EditServiceAccount = 22;

    public const int ReadServiceAccount = 23;

    public const int CreateSupplyOrder = 24;

    public const int EditSupplyOrder = 25;

    public const int PlaceSupplyOrder = 26;

    public const int ReceiveSupplyOrder = 27;

    public const int CancelSupplyOrder = 28;

    public const int CloseSupplyOrder = 29;

    public const int ReadSupplyOrders = 30;

    public const int ActivateUser = 31;

    public const int ActivateUserGroup = 32;

    public const int ActivateServiceAccount = 33;

    public const int MoveItem = 34;

    public const int ChangeUserPermissions = 35;

    public const int ChangeUserGroupPermissions = 36;

    public const int ChangeServiceAccountPermissions = 37;

    public const int ChangeUserPartitions = 38;

    public const int ChangeUserGroupPartitions = 39;

    public const int ChangeServiceAccountPartitions = 40;

    public const int ChangeUserGroupParent = 41;

    public const int ChangePartitionParent = 42;

    public const int RotateServiceAccountSecret = 43;

    public const int ChangeArticlePartitions = 44;

    public const int ChangeItemPartitions = 45;

    public const int ActivateArticle = 46;

    public const int ReadArticleEvents = 47;

    public const int ReadArticle = 48;

    public const int ReadItem = 49;

    public const int ReadUser = 50;

    public const int ReadUserGroup = 51;

    public const int ReadPartition = 52;

    public const int ReadUserEvents = 53;

    public const int ReadUserGroupEvents = 54;

    public const int ReadServiceAccountEvents = 55;

    public const int ReadPartitionEvents = 56;

    public const int ReadSettings = 57;

    public const int EditSettings = 58;

    public const int ReadItemEvents = 59;

    public const int MarkItemLost = 60;

    public const int AssembleArticle = 61;

    public const int FixItem = 62;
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
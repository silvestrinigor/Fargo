using Fargo.Web.Authentication;

namespace Fargo.Web.Common;

/// <summary>
/// One permission of the API (<c>ActionType</c>) as the permission editor shows it.
/// </summary>
/// <param name="Name">The <c>ActionType</c> name. Its label is <c>Permission_{Name}</c> in <c>PermissionText.resx</c>.</param>
public sealed record PermissionInfo(int Value, string Name);

/// <summary>
/// The permissions of one kind of entity. Its title is <c>Group_{Key}</c> in <c>PermissionText.resx</c>.
/// </summary>
public sealed record PermissionGroup(string Key, IReadOnlyList<PermissionInfo> Permissions);

/// <summary>
/// Every permission the API knows, grouped by the entity it is about, in the order the editor shows them.
/// </summary>
public static class PermissionCatalog
{
    public static readonly IReadOnlyList<PermissionGroup> Groups =
    [
        Group("Articles",
            P(FargoPermissions.ReadArticle, nameof(FargoPermissions.ReadArticle)),
            P(FargoPermissions.CreateArticle, nameof(FargoPermissions.CreateArticle)),
            P(FargoPermissions.EditArticle, nameof(FargoPermissions.EditArticle)),
            P(FargoPermissions.ActivateArticle, nameof(FargoPermissions.ActivateArticle)),
            P(FargoPermissions.ChangeArticlePartitions, nameof(FargoPermissions.ChangeArticlePartitions)),
            P(FargoPermissions.DeleteArticle, nameof(FargoPermissions.DeleteArticle)),
            P(FargoPermissions.AssembleArticle, nameof(FargoPermissions.AssembleArticle)),
            P(FargoPermissions.ReadArticleEvents, nameof(FargoPermissions.ReadArticleEvents))),
        Group("Items",
            P(FargoPermissions.ReadItem, nameof(FargoPermissions.ReadItem)),
            P(FargoPermissions.CreateItem, nameof(FargoPermissions.CreateItem)),
            P(FargoPermissions.EditItem, nameof(FargoPermissions.EditItem)),
            P(FargoPermissions.MoveItem, nameof(FargoPermissions.MoveItem)),
            P(FargoPermissions.MarkItemLost, nameof(FargoPermissions.MarkItemLost)),
            P(FargoPermissions.FixItem, nameof(FargoPermissions.FixItem)),
            P(FargoPermissions.ChangeItemPartitions, nameof(FargoPermissions.ChangeItemPartitions)),
            P(FargoPermissions.DeleteItem, nameof(FargoPermissions.DeleteItem)),
            P(FargoPermissions.ReadItemEvents, nameof(FargoPermissions.ReadItemEvents))),
        Group("Partitions",
            P(FargoPermissions.ReadPartition, nameof(FargoPermissions.ReadPartition)),
            P(FargoPermissions.CreatePartition, nameof(FargoPermissions.CreatePartition)),
            P(FargoPermissions.EditPartition, nameof(FargoPermissions.EditPartition)),
            P(FargoPermissions.ChangePartitionParent, nameof(FargoPermissions.ChangePartitionParent)),
            P(FargoPermissions.DeletePartition, nameof(FargoPermissions.DeletePartition)),
            P(FargoPermissions.ReadPartitionEvents, nameof(FargoPermissions.ReadPartitionEvents))),
        Group("Users",
            P(FargoPermissions.ReadUser, nameof(FargoPermissions.ReadUser)),
            P(FargoPermissions.CreateUser, nameof(FargoPermissions.CreateUser)),
            P(FargoPermissions.EditUser, nameof(FargoPermissions.EditUser)),
            P(FargoPermissions.ActivateUser, nameof(FargoPermissions.ActivateUser)),
            P(FargoPermissions.ChangeAnotherUserPassword, nameof(FargoPermissions.ChangeAnotherUserPassword)),
            P(FargoPermissions.ChangeUserGroupMembers, nameof(FargoPermissions.ChangeUserGroupMembers)),
            P(FargoPermissions.ChangeUserPermissions, nameof(FargoPermissions.ChangeUserPermissions)),
            P(FargoPermissions.ChangeUserPartitions, nameof(FargoPermissions.ChangeUserPartitions)),
            P(FargoPermissions.DeleteUser, nameof(FargoPermissions.DeleteUser)),
            P(FargoPermissions.ReadUserEvents, nameof(FargoPermissions.ReadUserEvents))),
        Group("UserGroups",
            P(FargoPermissions.ReadUserGroup, nameof(FargoPermissions.ReadUserGroup)),
            P(FargoPermissions.CreateUserGroup, nameof(FargoPermissions.CreateUserGroup)),
            P(FargoPermissions.EditUserGroup, nameof(FargoPermissions.EditUserGroup)),
            P(FargoPermissions.ActivateUserGroup, nameof(FargoPermissions.ActivateUserGroup)),
            P(FargoPermissions.ChangeUserGroupParent, nameof(FargoPermissions.ChangeUserGroupParent)),
            P(FargoPermissions.ChangeUserGroupPermissions, nameof(FargoPermissions.ChangeUserGroupPermissions)),
            P(FargoPermissions.ChangeUserGroupPartitions, nameof(FargoPermissions.ChangeUserGroupPartitions)),
            P(FargoPermissions.DeleteUserGroup, nameof(FargoPermissions.DeleteUserGroup)),
            P(FargoPermissions.ReadUserGroupEvents, nameof(FargoPermissions.ReadUserGroupEvents))),
        Group("ServiceAccounts",
            P(FargoPermissions.ReadServiceAccount, nameof(FargoPermissions.ReadServiceAccount)),
            P(FargoPermissions.CreateServiceAccount, nameof(FargoPermissions.CreateServiceAccount)),
            P(FargoPermissions.EditServiceAccount, nameof(FargoPermissions.EditServiceAccount)),
            P(FargoPermissions.ActivateServiceAccount, nameof(FargoPermissions.ActivateServiceAccount)),
            P(FargoPermissions.RotateServiceAccountSecret, nameof(FargoPermissions.RotateServiceAccountSecret)),
            P(FargoPermissions.ChangeServiceAccountPermissions, nameof(FargoPermissions.ChangeServiceAccountPermissions)),
            P(FargoPermissions.ChangeServiceAccountPartitions, nameof(FargoPermissions.ChangeServiceAccountPartitions)),
            P(FargoPermissions.DeleteServiceAccount, nameof(FargoPermissions.DeleteServiceAccount)),
            P(FargoPermissions.ReadServiceAccountEvents, nameof(FargoPermissions.ReadServiceAccountEvents))),
        Group("SupplyOrders",
            P(FargoPermissions.ReadSupplyOrders, nameof(FargoPermissions.ReadSupplyOrders)),
            P(FargoPermissions.CreateSupplyOrder, nameof(FargoPermissions.CreateSupplyOrder)),
            P(FargoPermissions.EditSupplyOrder, nameof(FargoPermissions.EditSupplyOrder)),
            P(FargoPermissions.PlaceSupplyOrder, nameof(FargoPermissions.PlaceSupplyOrder)),
            P(FargoPermissions.ReceiveSupplyOrder, nameof(FargoPermissions.ReceiveSupplyOrder)),
            P(FargoPermissions.CancelSupplyOrder, nameof(FargoPermissions.CancelSupplyOrder)),
            P(FargoPermissions.CloseSupplyOrder, nameof(FargoPermissions.CloseSupplyOrder))),
        Group("System",
            P(FargoPermissions.ReadAuditLogs, nameof(FargoPermissions.ReadAuditLogs)),
            P(FargoPermissions.ReadSettings, nameof(FargoPermissions.ReadSettings)),
            P(FargoPermissions.EditSettings, nameof(FargoPermissions.EditSettings)))
    ];

    /// <summary>The label key of a permission number; a number the catalog does not know falls back to <c>Permission_Unknown</c>.</summary>
    public static string LabelKey(int value)
        => Groups.SelectMany(g => g.Permissions).FirstOrDefault(p => p.Value == value) is { } info
            ? $"Permission_{info.Name}"
            : "Permission_Unknown";

    private static PermissionGroup Group(string key, params PermissionInfo[] permissions) => new(key, permissions);

    private static PermissionInfo P(int value, string name) => new(value, name);
}

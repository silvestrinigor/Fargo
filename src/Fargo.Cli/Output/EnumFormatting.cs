using System.Text;

namespace Fargo.Cli.Output;

/// <summary>
/// Mirrors the server's ArticleType enum.
/// </summary>
public enum ArticleType
{
    Default = 1,
    Variation = 2,
    Pack = 3,
    Kit = 4,
    Container = 5,
}

/// <summary>
/// Mirrors the server's ActorType enum.
/// </summary>
public enum ActorType
{
    User = 1,
    Service = 2,
}

/// <summary>
/// Mirrors the server's AuditLogType enum.
/// </summary>
public enum AuditLogType
{
    ArticleCreate = 101,
    ArticleUpdate = 102,
    ArticleSetActive = 103,
    ArticleSetPartitions = 104,
    ArticleDelete = 105,
    ArticleAssemble = 106,
    ArticleDisassemble = 107,
    ItemCreate = 201,
    ItemSetPartitions = 202,
    ItemSetLocation = 203,
    ItemRemoveFromContainer = 204,
    ItemDelete = 205,
    ItemSetLost = 207,
    PartitionCreate = 301,
    PartitionUpdate = 302,
    PartitionSetParent = 303,
    PartitionDelete = 304,
    UserCreate = 401,
    UserUpdate = 402,
    UserSetActive = 403,
    UserSetPermissions = 404,
    UserSetUserGroups = 405,
    UserSetPartitions = 406,
    UserResetPassword = 407,
    UserSetPasswordExpiration = 408,
    UserRemovePasswordExpiration = 409,
    UserDelete = 410,
    UserGroupCreate = 501,
    UserGroupUpdate = 502,
    UserGroupSetActive = 503,
    UserGroupSetPermissions = 504,
    UserGroupSetPartitions = 505,
    UserGroupSetParent = 506,
    UserGroupRemoveParent = 507,
    UserGroupDelete = 508,
    ServiceAccountCreate = 601,
    ServiceAccountUpdate = 602,
    ServiceAccountSetActive = 603,
    ServiceAccountSetPermissions = 604,
    ServiceAccountSetPartitions = 605,
    ServiceAccountDelete = 606,
    ServiceAccountRotateSecret = 607,
    IdentityLogin = 701,
    IdentityLogout = 702,
    IdentityRefresh = 703,
    IdentityPasswordChange = 704,
    ServiceToken = 705,
    InitializeSystem = 801,
    SettingSet = 802,
    SupplyOrderCreate = 901,
    SupplyOrderAddLine = 902,
    SupplyOrderChangeLineQuantity = 903,
    SupplyOrderRemoveLine = 904,
    SupplyOrderSetReceivingContainer = 905,
    SupplyOrderPlace = 906,
    SupplyOrderReceive = 907,
    SupplyOrderCancel = 908,
    SupplyOrderClose = 909,
    StockAdd = 1001,
    StockRemove = 1002,
    StockMove = 1003,
    StockMarkLost = 1004,
    StockMarkFound = 1005,
    StockAssemble = 1006,
    StockDisassemble = 1007,
}

/// <summary>
/// Mirrors the server's AuditSourceType enum.
/// </summary>
public enum AuditSourceType
{
    Api = 1,
    Integration = 2,
    System = 3,
}

/// <summary>
/// Mirrors the server's ArticleEventType enum.
/// </summary>
public enum ArticleEventType
{
    Created = 1,
    Edited = 2,
    Activated = 3,
    Deactivated = 4,
    PartitionsChanged = 5,
}

/// <summary>
/// Mirrors the server's UserEventType enum.
/// </summary>
public enum UserEventType
{
    Created = 1,
    Edited = 2,
    Activated = 3,
    Deactivated = 4,
    PermissionsChanged = 5,
    UserGroupsChanged = 6,
    PartitionsChanged = 7,
    PasswordReset = 8,
    PasswordExpirationChanged = 9,
}

/// <summary>
/// Mirrors the server's UserGroupEventType enum.
/// </summary>
public enum UserGroupEventType
{
    Created = 1,
    Edited = 2,
    Activated = 3,
    Deactivated = 4,
    PermissionsChanged = 5,
    PartitionsChanged = 6,
    ParentChanged = 7,
}

/// <summary>
/// Mirrors the server's ServiceAccountEventType enum.
/// </summary>
public enum ServiceAccountEventType
{
    Created = 1,
    Edited = 2,
    Activated = 3,
    Deactivated = 4,
    PermissionsChanged = 5,
    PartitionsChanged = 6,
    SecretRotated = 7,
}

/// <summary>
/// Mirrors the server's PartitionEventType enum.
/// </summary>
public enum PartitionEventType
{
    Created = 1,
    Edited = 2,
    ParentChanged = 3,
}

/// <summary>
/// Mirrors the server's EntityType enum.
/// </summary>
public enum EntityType
{
    Article = 0,
    Item = 1,
    Actor = 2,
    UserGroup = 3,
    Partition = 4,
    AuditLog = 5,
}

/// <summary>
/// Mirrors the server's ActionType enum.
/// </summary>
public enum ActionType
{
    CreateArticle = 1,
    EditArticle = 2,
    DeleteArticle = 3,
    ActivateArticle = 4,
    ChangeArticlePartitions = 5,
    ReadArticle = 6,
    ReadArticleEvents = 7,
    AssembleArticle = 8,
    CreateItem = 101,
    EditItem = 102,
    DeleteItem = 103,
    MoveItem = 104,
    MarkItemLost = 105,
    FixItem = 106,
    ChangeItemPartitions = 107,
    ReadItem = 108,
    ReadItemEvents = 109,
    CreateUser = 201,
    EditUser = 202,
    DeleteUser = 203,
    ActivateUser = 204,
    ChangeAnotherUserPassword = 205,
    ChangeUserPermissions = 206,
    ChangeUserPartitions = 207,
    ReadUser = 208,
    ReadUserEvents = 209,
    CreateUserGroup = 301,
    EditUserGroup = 302,
    DeleteUserGroup = 303,
    ActivateUserGroup = 304,
    ChangeUserGroupMembers = 305,
    ChangeUserGroupPermissions = 306,
    ChangeUserGroupPartitions = 307,
    ChangeUserGroupParent = 308,
    ReadUserGroup = 309,
    ReadUserGroupEvents = 310,
    CreateServiceAccount = 401,
    EditServiceAccount = 402,
    DeleteServiceAccount = 403,
    ActivateServiceAccount = 404,
    RotateServiceAccountSecret = 405,
    ChangeServiceAccountPermissions = 406,
    ChangeServiceAccountPartitions = 407,
    ReadServiceAccount = 408,
    ReadServiceAccountEvents = 409,
    CreateSupplyOrder = 501,
    EditSupplyOrder = 502,
    PlaceSupplyOrder = 503,
    ReceiveSupplyOrder = 504,
    CancelSupplyOrder = 505,
    CloseSupplyOrder = 506,
    ReadSupplyOrders = 507,
    CreatePartition = 601,
    EditPartition = 602,
    DeletePartition = 603,
    ChangePartitionParent = 604,
    ReadPartition = 605,
    ReadPartitionEvents = 606,
    ReadSystem = 701,
    EditSystem = 702,
    ReadAuditLogs = 801,
}

/// <summary>
/// Mirrors the server's ItemStatus enum.
/// </summary>
public enum ItemStatus
{
    Active = 1,
    Lost = 2,
    Consumed = 3,
}

/// <summary>
/// Mirrors the server's EventType enum, the scopes of an event retention.
/// </summary>
public enum EventType
{
    Article = 1,
    User = 2,
    UserGroup = 3,
    ServiceAccount = 4,
    Partition = 5,
    Container = 6,
    Stock = 7,
}

/// <summary>
/// Mirrors the server's ItemEventType enum.
/// </summary>
public enum ItemEventType
{
    CapacityChanged = 1,
    PartitionsChanged = 2,
    Created = 3,
    Moved = 4,
    Lost = 5,
    Found = 6,
    Expired = 7,
    Consumed = 8,
    Restored = 9,
    Fixed = 10,
    Unfixed = 11,
}

/// <summary>
/// Mirrors the server's StockEventType enum.
/// </summary>
public enum StockEventType
{
    StockAdded = 1,
    StockRemoved = 2,
    StockMovedTo = 3,
    StockMovedFrom = 4,
    StockLost = 5,
    StockFound = 6,
    StockConsumed = 7,
    StockProduced = 8,
    StockOpeningBalance = 9,
}

/// <summary>
/// Mirrors the server's StockEffect enum.
/// </summary>
public enum StockEffect
{
    Increase = 1,
    Decrease = 2,
}

/// <summary>
/// Mirrors the server's CapacityBand enum.
/// </summary>
public enum CapacityBand
{
    None = 0,
    Half = 1,
    High = 2,
    Critical = 3,
    Reached = 4,
    Exceeded = 5,
}

/// <summary>
/// Mirrors the server's SettingKey enum.
/// </summary>
public enum SettingKey
{
    AuditLogRetention = 2,
    StockEventRetention = 3,
}

/// <summary>
/// Mirrors the server's ArticleTrackingMode enum.
/// </summary>
public enum ArticleTrackingMode
{
    Entity = 1,
    Event = 2,
}

/// <summary>
/// Formats enum values as kebab-case names for display.
/// </summary>
public static class EnumFormatting
{
    /// <summary>
    /// Returns <see langword="null"/> for a null code and "unknown (N)" for a code the enum does not define.
    /// </summary>
    public static string? Format<TEnum>(int? code) where TEnum : struct, Enum
    {
        if (code is null)
        {
            return null;
        }

        if (Enum.IsDefined(typeof(TEnum), code.Value))
        {
            var name = Enum.GetName(typeof(TEnum), code.Value)!;
            return ToKebabCase(name);
        }

        return $"unknown ({code.Value})";
    }

    public static string Format<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        return ToKebabCase(value.ToString());
    }

    public static string ToKebabCase(string name)
    {
        var builder = new StringBuilder(name.Length + 8);

        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];

            if (char.IsUpper(c))
            {
                if (i > 0)
                {
                    builder.Append('-');
                }

                builder.Append(char.ToLowerInvariant(c));
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}

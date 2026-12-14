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
    Legacy = 99,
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
    Http = 1,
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
    ArticleItemEvent = 6,
}

/// <summary>
/// Mirrors the server's ActionType enum.
/// </summary>
public enum ActionType
{
    CreateArticle = 1,
    DeleteArticle = 2,
    EditArticle = 3,
    CreateItem = 4,
    DeleteItem = 5,
    EditItem = 6,
    CreateUser = 7,
    DeleteUser = 8,
    EditUser = 9,
    ChangeAnotherUserPassword = 10,
    CreateUserGroup = 11,
    DeleteUserGroup = 12,
    EditUserGroup = 13,
    ChangeUserGroupMembers = 14,
    CreatePartition = 15,
    DeletePartition = 16,
    EditPartition = 17,
    ReadAuditLogs = 18,
    ReadArticleItemEvents = 19,
    CreateServiceAccount = 20,
    DeleteServiceAccount = 21,
    EditServiceAccount = 22,
    ReadServiceAccount = 23,
    CreateSupplyOrder = 24,
    EditSupplyOrder = 25,
    PlaceSupplyOrder = 26,
    ReceiveSupplyOrder = 27,
    CancelSupplyOrder = 28,
    CloseSupplyOrder = 29,
    ReadSupplyOrders = 30,
    ActivateUser = 31,
    ActivateUserGroup = 32,
    ActivateServiceAccount = 33,
    MoveItem = 34,
    ChangeUserPermissions = 35,
    ChangeUserGroupPermissions = 36,
    ChangeServiceAccountPermissions = 37,
    ChangeUserPartitions = 38,
    ChangeUserGroupPartitions = 39,
    ChangeServiceAccountPartitions = 40,
    ChangeUserGroupParent = 41,
    ChangePartitionParent = 42,
    RotateServiceAccountSecret = 43,
    ChangeArticlePartitions = 44,
    ChangeItemPartitions = 45,
    ActivateArticle = 46,
    ReadArticleEvents = 47,
    ReadArticle = 48,
    ReadItem = 49,
    ReadUser = 50,
    ReadUserGroup = 51,
    ReadPartition = 52,
    ReadUserEvents = 53,
    ReadUserGroupEvents = 54,
    ReadServiceAccountEvents = 55,
    ReadPartitionEvents = 56,
    ReadSettings = 57,
    EditSettings = 58,
    ReadItemEvents = 59,
    MarkItemLost = 60,
    AssembleArticle = 61,
}

/// <summary>
/// Mirrors the server's ArticleItemEventType enum.
/// </summary>
public enum ArticleItemEventType
{
    Moved = 1,
    Added = 2,
    Removed = 3,
    OpeningBalance = 4,
    Lost = 5,
    Found = 6,
    Consumed = 8,
    Produced = 9,
    Assembled = 10,
    Disassembled = 11,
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
    Item = 0,
    Article = 1,
    User = 2,
    UserGroup = 3,
    ServiceAccount = 4,
    Partition = 5,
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
    StockAdded = 12,
    StockRemoved = 13,
    StockMovedTo = 14,
    StockMovedFrom = 15,
    StockLost = 16,
    StockFound = 17,
    StockConsumed = 18,
    StockProduced = 19,
    StockOpeningBalance = 20,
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
    EventRetention = 1,
    AuditLogRetention = 2,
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

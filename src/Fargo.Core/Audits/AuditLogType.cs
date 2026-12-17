namespace Fargo.Core.Audits;

/// <summary>
/// The command an audit log records, one member per audited command. The member is named after the command
/// without its Command suffix.
/// </summary>
/// <remarks>
/// Values are stored in the database and in the <c>audit_log_types</c> reference table, so they are append-only.
/// Each area has its own hundred.
/// </remarks>
public enum AuditLogType
{
    /// <summary>
    /// An audit log written before types were one per command, whose command no longer exists.
    /// </summary>
    Legacy = 99,

    // Articles
    ArticleCreate = 101,
    ArticleUpdate = 102,
    ArticleSetActive = 103,
    ArticleSetPartitions = 104,
    ArticleDelete = 105,
    // Kit assembly, done on items (106, 107 kept from when it lived under articles).
    ItemAssemble = 106,
    ItemDisassemble = 107,
    ArticleCreateVariation = 108,
    ArticleCreatePack = 109,
    ArticleCreateKit = 110,
    ArticleCreateContainer = 111,

    // Items
    ItemCreate = 201,
    ItemSetPartitions = 202,
    ItemSetLocation = 203,
    ItemRemoveFromContainer = 204,
    ItemDelete = 205,
    // 206 was ArticleItemEventCreate, replaced by the Stock commands. Its audit logs are Legacy.
    ItemSetLost = 207,
    ItemSetFixed = 208,
    ItemUpdate = 209,

    // Partitions
    PartitionCreate = 301,
    PartitionUpdate = 302,
    PartitionSetParent = 303,
    PartitionDelete = 304,

    // Users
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

    // User groups
    UserGroupCreate = 501,
    UserGroupUpdate = 502,
    UserGroupSetActive = 503,
    UserGroupSetPermissions = 504,
    UserGroupSetPartitions = 505,
    UserGroupSetParent = 506,
    UserGroupRemoveParent = 507,
    UserGroupDelete = 508,

    // Service accounts
    ServiceAccountCreate = 601,
    ServiceAccountUpdate = 602,
    ServiceAccountSetActive = 603,
    ServiceAccountSetPermissions = 604,
    ServiceAccountSetPartitions = 605,
    ServiceAccountDelete = 606,
    ServiceAccountRotateSecret = 607,

    // Identity
    IdentityLogin = 701,
    IdentityLogout = 702,
    IdentityRefresh = 703,
    IdentityPasswordChange = 704,
    ServiceToken = 705,

    // System
    InitializeSystem = 801,
    SettingSet = 802,

    // Supply orders
    SupplyOrderCreate = 901,
    SupplyOrderAddLine = 902,
    SupplyOrderChangeLineQuantity = 903,
    SupplyOrderRemoveLine = 904,
    SupplyOrderSetReceivingContainer = 905,
    SupplyOrderPlace = 906,
    SupplyOrderReceive = 907,
    SupplyOrderCancel = 908,
    SupplyOrderClose = 909,

    // Event-tracked stock
    StockAdd = 1001,
    StockRemove = 1002,
    StockMove = 1003,
    StockMarkLost = 1004,
    StockMarkFound = 1005,
    StockAssemble = 1006,
    StockDisassemble = 1007,
}

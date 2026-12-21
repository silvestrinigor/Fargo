namespace Fargo.Core.Entities.Actors;

/// <summary>
/// A permission an actor can hold. Values are grouped into a hundred-wide band per area so related
/// permissions sort together and new ones fit without renumbering: Articles 1–99, Items 101–199,
/// Users 201–299, UserGroups 301–399, ServiceAccounts 401–499, SupplyOrders 501–599, Partitions
/// 601–699, System 701–799, Audit 801–899.
/// </summary>
/// <remarks>
/// Stored in the database and in the <c>action_types</c> reference table, keyed by number, so a value is
/// never reused for a different permission.
/// </remarks>
public enum ActionType
{
    // Articles (1–99)
    CreateArticle = 1,
    EditArticle = 2,
    DeleteArticle = 3,

    /// <summary>
    /// Activates or deactivates an article.
    /// </summary>
    ActivateArticle = 4,

    /// <summary>
    /// Changes the partitions an article belongs to, which decides who can see and use it.
    /// </summary>
    ChangeArticlePartitions = 5,

    /// <summary>
    /// Reads articles, their inventory and their external ids.
    /// </summary>
    ReadArticle = 6,

    /// <summary>
    /// Reads the history of events of the articles the actor can access.
    /// </summary>
    ReadArticleEvents = 7,

    /// <summary>
    /// Assembles or disassembles a kit or pack: consuming components into a kit, or restoring them from one. It is a
    /// stock operation of its own, separate from creating or deleting items.
    /// </summary>
    AssembleArticle = 8,

    // Items (101–199)
    CreateItem = 101,

    /// <summary>
    /// Changes an item's own optional name and note, which are metadata and not stock or location.
    /// </summary>
    EditItem = 102,

    DeleteItem = 103,

    /// <summary>
    /// Places an item inside a container or removes it from its container.
    /// </summary>
    MoveItem = 104,

    /// <summary>
    /// Marks an item lost or found, and records lost or found event-tracked stock. It is an inventory adjustment, so it is
    /// separate from moving an item.
    /// </summary>
    MarkItemLost = 105,

    /// <summary>
    /// Fixes an item in place or releases it. A fixed item cannot be moved into another container or removed from its
    /// container, so it is separate from moving an item.
    /// </summary>
    FixItem = 106,

    /// <summary>
    /// Changes the partitions an item belongs to, which decides who can see and use it.
    /// </summary>
    ChangeItemPartitions = 107,

    /// <summary>
    /// Reads items, their location, their movements and the inventory of containers.
    /// </summary>
    ReadItem = 108,

    /// <summary>
    /// Reads the history of events of the container items the actor can access.
    /// </summary>
    ReadItemEvents = 109,

    // Users (201–299)
    CreateUser = 201,
    EditUser = 202,
    DeleteUser = 203,

    /// <summary>
    /// Activates or deactivates a user.
    /// </summary>
    ActivateUser = 204,

    ChangeAnotherUserPassword = 205,

    /// <summary>
    /// Grants and revokes the direct permissions of a user.
    /// </summary>
    ChangeUserPermissions = 206,

    /// <summary>
    /// Changes the partitions a user belongs to and the partitions it can access.
    /// </summary>
    ChangeUserPartitions = 207,

    /// <summary>
    /// Reads other users. A user can always read itself.
    /// </summary>
    ReadUser = 208,

    ReadUserEvents = 209,

    // UserGroups (301–399)
    CreateUserGroup = 301,
    EditUserGroup = 302,
    DeleteUserGroup = 303,

    /// <summary>
    /// Activates or deactivates a user group.
    /// </summary>
    ActivateUserGroup = 304,

    ChangeUserGroupMembers = 305,

    /// <summary>
    /// Grants and revokes the permissions of a user group, which every member inherits.
    /// </summary>
    ChangeUserGroupPermissions = 306,

    /// <summary>
    /// Changes the partitions a user group belongs to and the partitions it can access.
    /// </summary>
    ChangeUserGroupPartitions = 307,

    /// <summary>
    /// Sets or clears the parent of a user group, which passes the parent's permissions down to the group's members.
    /// </summary>
    ChangeUserGroupParent = 308,

    ReadUserGroup = 309,

    ReadUserGroupEvents = 310,

    // ServiceAccounts (401–499)
    CreateServiceAccount = 401,

    /// <summary>
    /// Also covers rotating the service account's secret.
    /// </summary>
    EditServiceAccount = 402,

    DeleteServiceAccount = 403,

    /// <summary>
    /// Activates or deactivates a service account.
    /// </summary>
    ActivateServiceAccount = 404,

    /// <summary>
    /// Replaces a service account's secret. Separate from <see cref="EditServiceAccount"/> so it can be granted on its own.
    /// </summary>
    RotateServiceAccountSecret = 405,

    /// <summary>
    /// Grants and revokes the permissions of a service account.
    /// </summary>
    ChangeServiceAccountPermissions = 406,

    /// <summary>
    /// Changes the partitions a service account belongs to and the partitions it can access.
    /// </summary>
    ChangeServiceAccountPartitions = 407,

    ReadServiceAccount = 408,

    ReadServiceAccountEvents = 409,

    // SupplyOrders (501–599)
    CreateSupplyOrder = 501,

    /// <summary>
    /// Covers draft lines, description and receiving container.
    /// </summary>
    EditSupplyOrder = 502,

    PlaceSupplyOrder = 503,
    ReceiveSupplyOrder = 504,
    CancelSupplyOrder = 505,
    CloseSupplyOrder = 506,
    ReadSupplyOrders = 507,

    // Partitions (601–699)
    CreatePartition = 601,
    EditPartition = 602,
    DeletePartition = 603,

    /// <summary>
    /// Moves a partition under another parent, which changes who can access it.
    /// </summary>
    ChangePartitionParent = 604,

    ReadPartition = 605,

    ReadPartitionEvents = 606,

    // System (701–799)

    /// <summary>
    /// Reads the system settings (retention and event publication).
    /// </summary>
    ReadSystem = 701,

    /// <summary>
    /// Changes the system settings.
    /// </summary>
    EditSystem = 702,

    // Audit (801–899)
    ReadAuditLogs = 801,
}

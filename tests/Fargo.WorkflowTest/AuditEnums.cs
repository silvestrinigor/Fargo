namespace Fargo.WorkflowTest;

/// <summary>
/// The actor-type codes as exposed by the API. Mirrors
/// <c>Fargo.Core.Entities.Actors.ActorType</c>; the generated client transmits them as
/// plain integers.
/// </summary>
internal static class ActorTypes
{
    public const int User = 1;

    public static string Name(int? code) => code switch
    {
        User => "User",
        null => "(none)",
        _ => $"ActorType({code})",
    };
}

/// <summary>
/// The entity-type codes as exposed by the API. Mirrors
/// <c>Fargo.Core.Entities.EntityType</c>.
/// </summary>
internal static class EntityTypes
{
    public const int Article = 0;
    public const int Item = 1;
    public const int User = 2;
    public const int UserGroup = 3;
    public const int Partition = 4;
    public const int AuditLog = 5;

    public static string Name(int? code) => code switch
    {
        Article => "Article",
        Item => "Item",
        User => "User",
        UserGroup => "UserGroup",
        Partition => "Partition",
        AuditLog => "AuditLog",
        null => "(none)",
        _ => $"EntityType({code})",
    };
}

/// <summary>
/// The audit-log-type codes as exposed by the API. Mirrors
/// <c>Fargo.Core</c>'s <c>AuditLogType</c> enum.
/// </summary>
internal static class AuditLogTypes
{
    public const int PartitionCreate = 301;
    public const int UserUpdate = 402;
    public const int UserSetActive = 403;
    public const int UserDelete = 410;
    public const int StockAdd = 1001;
    public const int StockRemove = 1002;
    public const int StockMove = 1003;
    public const int StockMarkLost = 1004;
    public const int StockMarkFound = 1005;
    public const int StockAssemble = 1006;
    public const int StockDisassemble = 1007;
    public const int UserSetPermissions = 404;

    public static string Name(int? code) => code switch
    {
        PartitionCreate => "PartitionCreate",
        UserUpdate => "UserUpdate",
        UserSetActive => "UserSetActive",
        UserDelete => "UserDelete",
        StockAdd => "StockAdd",
        StockRemove => "StockRemove",
        StockMove => "StockMove",
        StockMarkLost => "StockMarkLost",
        StockMarkFound => "StockMarkFound",
        StockAssemble => "StockAssemble",
        StockDisassemble => "StockDisassemble",
        UserSetPermissions => "UserSetPermissions",
        null => "(none)",
        _ => $"AuditLogType({code})",
    };
}

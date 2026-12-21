namespace Fargo.WorkflowTest;

/// <summary>
/// The permission action codes as exposed by the API. These mirror
/// <c>Fargo.Core.Entities.Actors.ActionType</c>; the generated client transmits them as
/// plain integers (<c>List&lt;int?&gt;</c>), so the workflow references them by
/// these named constants for readability.
/// </summary>
internal static class ActionTypes
{
    public const int CreateArticle = 1;
    public const int EditArticle = 2;
    public const int DeleteArticle = 3;
    public const int ActivateArticle = 4;
    public const int ChangeArticlePartitions = 5;
    public const int ReadArticle = 6;
    public const int ReadArticleEvents = 7;
    public const int CreateItem = 101;
    public const int EditItem = 102;
    public const int DeleteItem = 103;
    public const int MoveItem = 104;
    public const int MarkItemLost = 105;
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
    public const int ReadSettings = 701;
    public const int EditSettings = 702;
    public const int ReadAuditLogs = 801;

    public static string Name(int code) => code switch
    {
        CreateArticle => "CreateArticle",
        DeleteArticle => "DeleteArticle",
        EditArticle => "EditArticle",
        CreateItem => "CreateItem",
        DeleteItem => "DeleteItem",
        EditItem => "EditItem",
        CreateUser => "CreateUser",
        DeleteUser => "DeleteUser",
        EditUser => "EditUser",
        ChangeAnotherUserPassword => "ChangeAnotherUserPassword",
        CreateUserGroup => "CreateUserGroup",
        DeleteUserGroup => "DeleteUserGroup",
        EditUserGroup => "EditUserGroup",
        ChangeUserGroupMembers => "ChangeUserGroupMembers",
        CreatePartition => "CreatePartition",
        DeletePartition => "DeletePartition",
        EditPartition => "EditPartition",
        ReadAuditLogs => "ReadAuditLogs",
        CreateServiceAccount => "CreateServiceAccount",
        DeleteServiceAccount => "DeleteServiceAccount",
        EditServiceAccount => "EditServiceAccount",
        ReadServiceAccount => "ReadServiceAccount",
        CreateSupplyOrder => "CreateSupplyOrder",
        EditSupplyOrder => "EditSupplyOrder",
        PlaceSupplyOrder => "PlaceSupplyOrder",
        ReceiveSupplyOrder => "ReceiveSupplyOrder",
        CancelSupplyOrder => "CancelSupplyOrder",
        CloseSupplyOrder => "CloseSupplyOrder",
        ReadSupplyOrders => "ReadSupplyOrders",
        ActivateUser => "ActivateUser",
        ActivateUserGroup => "ActivateUserGroup",
        ActivateServiceAccount => "ActivateServiceAccount",
        MoveItem => "MoveItem",
        ChangeUserPermissions => "ChangeUserPermissions",
        ChangeUserGroupPermissions => "ChangeUserGroupPermissions",
        ChangeServiceAccountPermissions => "ChangeServiceAccountPermissions",
        ChangeUserPartitions => "ChangeUserPartitions",
        ChangeUserGroupPartitions => "ChangeUserGroupPartitions",
        ChangeServiceAccountPartitions => "ChangeServiceAccountPartitions",
        ChangeUserGroupParent => "ChangeUserGroupParent",
        ChangePartitionParent => "ChangePartitionParent",
        RotateServiceAccountSecret => "RotateServiceAccountSecret",
        ChangeArticlePartitions => "ChangeArticlePartitions",
        ChangeItemPartitions => "ChangeItemPartitions",
        ActivateArticle => "ActivateArticle",
        ReadArticleEvents => "ReadArticleEvents",
        ReadArticle => "ReadArticle",
        ReadItem => "ReadItem",
        ReadUser => "ReadUser",
        ReadUserGroup => "ReadUserGroup",
        ReadPartition => "ReadPartition",
        ReadUserEvents => "ReadUserEvents",
        ReadUserGroupEvents => "ReadUserGroupEvents",
        ReadServiceAccountEvents => "ReadServiceAccountEvents",
        ReadPartitionEvents => "ReadPartitionEvents",
        ReadSettings => "ReadSettings",
        EditSettings => "EditSettings",
        ReadItemEvents => "ReadItemEvents",
        MarkItemLost => "MarkItemLost",
        _ => $"Action({code})",
    };
}

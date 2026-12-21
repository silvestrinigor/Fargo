namespace Fargo.SimulationWorker;

/// <summary>
/// The server enum codes exposed by the API as plain integers. These mirror the
/// Fargo.Core enums; the generated client transmits them numerically.
/// </summary>
internal static class FargoCodes
{
    // ArticleTrackingMode (Fargo.Core.Entities.Articles.ArticleTrackingMode).
    public const int TrackingEntity = 1;
    public const int TrackingEvent = 2;


    // ActionType permission codes (Fargo.Core.Entities.Actors.ActionType).
    public const int CreateArticle = 1;
    public const int EditArticle = 2;
    public const int DeleteArticle = 3;
    public const int CreateItem = 101;
    public const int EditItem = 102;
    public const int DeleteItem = 103;
    public const int MoveItem = 104;
    public const int ReadItemEvents = 109;
    public const int ReadArticle = 6;
    public const int ReadItem = 108;
    public const int ReadAuditLogs = 801;
}

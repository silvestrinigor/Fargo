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
    public const int DeleteArticle = 2;
    public const int EditArticle = 3;
    public const int CreateItem = 4;
    public const int DeleteItem = 5;
    public const int EditItem = 6;
    public const int MoveItem = 34;
    public const int ReadAuditLogs = 18;
    public const int ReadItemEvents = 59;
    public const int ReadArticle = 48;
    public const int ReadItem = 49;
}

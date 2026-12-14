using System.Text.Json.Nodes;

namespace Fargo.RealtimeHub.Contracts;

/// <summary>
/// Tells a client that an entity changed, and what happened to it. It carries no
/// entity state: the client reads the entity again through the API, which applies
/// the actor's permissions and partition access to that read.
/// </summary>
/// <remarks>
/// A notification is sent only to connections whose actor can access at least one
/// of the entity's partitions. <see cref="Data"/> is added only for a connection whose
/// actor also holds the permission to read that information through the API.
/// </remarks>
/// <param name="EntityType">The kind of entity, one of <see cref="EntityTypes"/>.</param>
/// <param name="ChangeType">The coarse change, one of <see cref="ChangeTypes"/>.</param>
/// <param name="EventType">
/// What happened, as <c>&lt;entity&gt;.&lt;change&gt;</c> in kebab case, for example <c>item.moved</c>,
/// <c>user.permissions-changed</c> or <c>article-item.removed</c>. It is the routing key of the integration event, so
/// it names the entity the event is about; for a stock change that is <c>article-item</c> while
/// <see cref="EntityType"/> is the article. New values can appear, so clients should treat an unknown one like
/// <see cref="ChangeType"/>.
/// </param>
/// <param name="ActorGuid">
/// The user or service account that made the change. It is the system actor when neither caused it.
/// </param>
/// <param name="EventId">The event identifier; delivery is at-least-once, so a client may see it twice.</param>
/// <param name="OccurredAt">The instant, in UTC, at which the change was saved.</param>
/// <param name="Data">
/// Details of the change, or <see langword="null"/> when the actor may not read them or there are none. A key that is not
/// known should be ignored.
/// <list type="bullet">
///   <item><description><c>name</c>: the name of the entity; for an item and a container, the name of its article. It is
///   the name at the time of the change, so it is the only way to name a deleted entity.</description></item>
///   <item><description><c>changedFields</c>: the names, never the values, of the fields an edit changed.</description></item>
///   <item><description>Stock and item events: <c>articleGuid</c>, <c>itemGuid</c>, <c>quantity</c>, 
///   <c>fromItemContainerGuid</c> and <c>toItemContainerGuid</c>, as they apply to the event.</description></item>
///   <item><description>A container capacity change: <c>previousBand</c>, <c>newBand</c>, <c>usedMass</c> and <c>maxMass</c>.</description></item>
/// </list>
/// </param>
public sealed record EntityChangedNotification(
    string EntityType,
    Guid Guid,
    string ChangeType,
    string EventType,
    Guid ActorGuid,
    Guid EventId,
    DateTimeOffset OccurredAt,
    JsonObject? Data = null)
{
    /// <summary>
    /// The values of <see cref="EntityType"/>.
    /// </summary>
    public static class EntityTypes
    {
        public const string Article = "article";

        public const string Item = "item";

        public const string User = "user";

        public const string UserGroup = "user-group";

        public const string ServiceAccount = "service-account";

        public const string Partition = "partition";
    }

    /// <summary>
    /// The values of <see cref="ChangeType"/>.
    /// </summary>
    public static class ChangeTypes
    {
        public const string Created = "created";

        /// <summary>
        /// The entity, or one of its parts, was edited, or its state changed (activated, moved, permissions changed,
        /// and so on).
        /// </summary>
        public const string Edited = "edited";

        /// <summary>
        /// The stock of an article changed. The entity is the article; read its inventory again.
        /// </summary>
        public const string StockChanged = "stock-changed";

        public const string Deleted = "deleted";
    }
}

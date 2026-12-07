namespace Fargo.Application.Inbox;

/// <remarks>
/// Stored in the database and in the <c>inbox_message_statuses</c> reference table, so the values are append-only.
/// </remarks>
public enum InboxMessageStatus
{
    /// <summary>
    /// Accepted, not yet applied. A message stays here while a transient failure is retried.
    /// </summary>
    Received = 1,

    Processed = 2,

    /// <summary>
    /// Rejected, or out of attempts. It is not retried and was sent to the dead-letter queue.
    /// </summary>
    Failed = 3,
}

namespace Fargo.Application.Inbox;

/// <summary>
/// The record of one message taken from the inbox queue, keyed by the producer's message id so a redelivery is
/// recognized and applied once.
/// </summary>
/// <remarks>
/// The actor is not a foreign key: a message from an unknown or deleted actor is still recorded as failed. Rows are
/// written by raw statements (see <c>IInboxMessageRepository</c>) so that two instances racing on the same id cannot
/// both insert it.
/// </remarks>
public sealed class InboxMessage
{
    public const int MessageTypeMaxLength = 100;

    public const int ErrorMaxLength = 2000;

    public const int CorrelationIdMaxLength = 200;

    public Guid MessageId { get; private init; }

    public Guid ActorGuid { get; private init; }

    public string MessageType { get; private init; } = null!;

    public InboxMessageStatus Status { get; private set; }

    public string? CorrelationId { get; private init; }

    public DateTimeOffset ReceivedAt { get; private init; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    public string? Error { get; private set; }

    // Required by EF Core.
    private InboxMessage() { }
}

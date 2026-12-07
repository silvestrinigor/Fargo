using System.Text.Json;

namespace Fargo.Application.Inbox;

/// <summary>
/// The body of a message on the inbox queue. <see cref="Payload"/> depends on <see cref="MessageType"/>.
/// </summary>
/// <param name="ActorGuid">
/// The actor the message acts as. The worker does not authenticate it: the broker decides who may publish, so only
/// trusted producers get publish rights.
/// </param>
/// <param name="MessageId">Unique per message; a repeated id is applied once.</param>
/// <param name="OccurredAt">When the producer observed the fact. Informational; the payload carries the event date.</param>
public sealed record InboxEnvelope(
    Guid ActorGuid,
    Guid MessageId,
    string MessageType,
    DateTimeOffset OccurredAt,
    JsonElement Payload)
{
    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Returns <see langword="null"/> when the body is not a complete envelope.
    /// </summary>
    public static InboxEnvelope? Deserialize(ReadOnlySpan<byte> body)
    {
        InboxEnvelope? envelope;

        try
        {
            envelope = JsonSerializer.Deserialize<InboxEnvelope>(body, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }

        // System.Text.Json leaves absent properties at their default value instead of failing.
        return envelope is null
            || envelope.ActorGuid == Guid.Empty
            || envelope.MessageId == Guid.Empty
            || string.IsNullOrWhiteSpace(envelope.MessageType)
            || envelope.MessageType.Length > InboxMessage.MessageTypeMaxLength
                ? null
                : envelope;
    }
}

/// <summary>
/// The AMQP headers that describe where a message came from.
/// </summary>
public sealed record InboxMessageHeaders(string? SourceIp = null, string? CorrelationId = null, string? UserAgent = null)
{
    public const string SourceIpHeader = "x-source-ip";

    public const string CorrelationIdHeader = "x-correlation-id";

    public const string UserAgentHeader = "x-user-agent";
}

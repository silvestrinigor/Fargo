using System.Net;
using System.Text.Json;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Application.Inbox;

public enum InboxOutcome
{
    Processed,

    /// <summary>
    /// The message id was already applied or already rejected; nothing ran.
    /// </summary>
    Duplicate,

    /// <summary>
    /// The message can never succeed as sent (unknown type, bad payload, unknown or inactive actor, permission or
    /// domain rule). It is recorded as failed and must not be retried.
    /// </summary>
    Rejected,
}

public sealed record InboxResult(InboxOutcome Outcome, string? Error = null);

/// <summary>
/// Applies one inbox message: records it, runs the handler of its type as the message's actor, and records the result.
/// </summary>
/// <remarks>
/// <para>
/// Use one instance per message, in its own DI scope: it configures the scoped <see cref="InboxExecutionContext"/>.
/// </para>
/// <para>
/// A failure the producer cannot fix by resending (a domain or authorization error) returns
/// <see cref="InboxOutcome.Rejected"/>. Any other exception, for example the database being down, propagates so the
/// caller can retry; the message stays <see cref="InboxMessageStatus.Received"/>. The change and its idempotency
/// record commit together, so a retry after a crash between the change and the "processed" mark does not apply it
/// twice for the commands that take an idempotency key, and the lost and found commands do nothing when repeated.
/// </para>
/// </remarks>
public sealed class InboxMessageProcessor
{
    private const int MaxRecordedError = InboxMessage.ErrorMaxLength;

    private readonly IInboxMessageRepository repository;
    private readonly InboxExecutionContext context;
    private readonly InboxMessageRegistry registry;
    private readonly IServiceProvider services;
    private readonly TimeProvider timeProvider;

    public InboxMessageProcessor(
        IInboxMessageRepository repository,
        InboxExecutionContext context,
        InboxMessageRegistry registry,
        IServiceProvider services,
        TimeProvider timeProvider)
    {
        this.repository = repository;
        this.context = context;
        this.registry = registry;
        this.services = services;
        this.timeProvider = timeProvider;
    }

    public async Task<InboxResult> ProcessAsync(
        InboxEnvelope envelope,
        InboxMessageHeaders headers,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(headers);

        var correlationId = Truncate(headers.CorrelationId, InboxMessage.CorrelationIdMaxLength);

        var inserted = await repository.TryReceiveAsync(
            envelope.MessageId, envelope.ActorGuid, envelope.MessageType, correlationId, timeProvider.GetUtcNow(), cancellationToken);

        if (!inserted && await repository.GetStatusAsync(envelope.MessageId, cancellationToken) is not InboxMessageStatus.Received)
        {
            return new InboxResult(InboxOutcome.Duplicate);
        }

        var route = registry.Find(envelope.MessageType);

        if (route is null)
        {
            return await RejectAsync(envelope, $"Unknown message type '{envelope.MessageType}'.", cancellationToken);
        }

        if (await repository.GetActorTypeAsync(envelope.ActorGuid, cancellationToken) is not { } actorType)
        {
            return await RejectAsync(envelope, $"Actor '{envelope.ActorGuid}' does not exist.", cancellationToken);
        }

        context.Begin(envelope.ActorGuid, actorType, ParseAddress(headers.SourceIp), correlationId);

        try
        {
            await route.InvokeAsync(services, envelope.MessageId, envelope.Payload, cancellationToken);
        }
        catch (Exception exception) when (exception is FargoApplicationException or FargoCoreException or JsonException)
        {
            return await RejectAsync(envelope, exception.Message, cancellationToken);
        }

        await repository.MarkProcessedAsync(envelope.MessageId, timeProvider.GetUtcNow(), cancellationToken);

        return new InboxResult(InboxOutcome.Processed);
    }

    /// <summary>
    /// Records a message as failed, for one that ran out of retries.
    /// </summary>
    public Task RecordFailedAsync(Guid messageId, string error, CancellationToken cancellationToken = default)
        => repository.MarkFailedAsync(messageId, Truncate(error, MaxRecordedError)!, timeProvider.GetUtcNow(), cancellationToken);

    private async Task<InboxResult> RejectAsync(InboxEnvelope envelope, string error, CancellationToken cancellationToken)
    {
        await RecordFailedAsync(envelope.MessageId, error, cancellationToken);

        return new InboxResult(InboxOutcome.Rejected, error);
    }

    private static IPAddress? ParseAddress(string? value)
        => IPAddress.TryParse(value?.Trim(), out var address)
            ? address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address
            : null;

    private static string? Truncate(string? value, int maxLength)
        => value is null || value.Length <= maxLength ? value : value[..maxLength];
}
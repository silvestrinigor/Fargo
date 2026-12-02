using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Application.Inbox;

/// <summary>
/// Binds one <c>messageType</c> to the type of its payload and to the handler that applies it.
/// </summary>
public abstract class InboxMessageRoute(string messageType)
{
    public string MessageType { get; } = messageType;

    /// <exception cref="JsonException">The payload does not fit the message type.</exception>
    public abstract Task InvokeAsync(
        IServiceProvider services, Guid messageId, JsonElement payload, CancellationToken cancellationToken);
}

public sealed class InboxMessageRoute<TPayload>(
    string messageType,
    Func<IServiceProvider, IInboxMessageHandler<TPayload>> handlerFactory) : InboxMessageRoute(messageType)
{
    public override Task InvokeAsync(
        IServiceProvider services, Guid messageId, JsonElement payload, CancellationToken cancellationToken)
    {
        if (payload.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            throw new JsonException($"The {MessageType} message has no payload.");
        }

        var value = payload.Deserialize<TPayload>(InboxEnvelope.JsonOptions)
            ?? throw new JsonException($"The {MessageType} payload is empty.");

        return handlerFactory(services).HandleAsync(messageId, value, cancellationToken);
    }
}

/// <summary>
/// The message types this host applies.
/// </summary>
public sealed class InboxMessageRegistry(IEnumerable<InboxMessageRoute> routes)
{
    private readonly Dictionary<string, InboxMessageRoute> routes =
        routes.ToDictionary(route => route.MessageType, StringComparer.Ordinal);

    public InboxMessageRoute? Find(string messageType)
        => routes.TryGetValue(messageType, out var route) ? route : null;
}
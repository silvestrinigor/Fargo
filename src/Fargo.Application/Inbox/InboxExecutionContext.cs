using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Requests;
using Fargo.Core.Audits;
using Fargo.Core.Entities.Actors;
using System.Net;

namespace Fargo.Application.Inbox;

/// <summary>
/// The actor and the origin of the message being applied, for the command handlers and the audit decorator. One scope
/// applies one message, so the host registers it scoped as both <see cref="ICurrentActor"/> and
/// <see cref="IRequestContext"/> in place of the HTTP implementations.
/// </summary>
public sealed class InboxExecutionContext : ICurrentActor, IRequestContext
{
    public Guid Guid { get; private set; }

    public ActorType ActorType { get; private set; }

    public bool IsAuthenticated { get; private set; }

    public AuditSourceType SourceType => AuditSourceType.Integration;

    public IPAddress? IpAddress { get; private set; }

    public bool IsLlmRequest => false;

    public string? CorrelationId { get; private set; }

    public void Begin(Guid actorGuid, ActorType actorType, IPAddress? ipAddress, string? correlationId)
    {
        Guid = actorGuid;
        ActorType = actorType;
        IsAuthenticated = true;
        IpAddress = ipAddress;
        CorrelationId = correlationId;
    }
}

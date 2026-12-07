namespace Fargo.Api.Discovery;

/// <summary>
/// What a logged-in client or integrator needs to know about the server: its version and the names of the messaging
/// it uses. It holds no addresses and no credentials.
/// </summary>
public sealed record ServerDiscoveryDto(
    ServerInfoDto Server,
    IntegrationEventsDiscoveryDto Events,
    InboxDiscoveryDto Inbox);

/// <summary>
/// <see cref="Version"/> is the build of the API, for example <c>1.4.0+5d938ce4</c>.
/// </summary>
public sealed record ServerInfoDto(string Version, IReadOnlyList<string> ApiVersions);

/// <summary>
/// The integration events. Each is published to <see cref="Exchange"/> with the routing key
/// <c>&lt;entity&gt;.&lt;change&gt;</c>, whose entity is one of <see cref="EntityTypes"/>, and carries
/// <see cref="SchemaVersion"/> in its <c>schema-version</c> header.
/// </summary>
public sealed record IntegrationEventsDiscoveryDto(
    string Exchange,
    int SchemaVersion,
    IReadOnlyList<string> EntityTypes);

/// <summary>
/// The inbox, where trusted producers publish commands. <see cref="MessageTypes"/> are the accepted
/// <c>messageType</c> values.
/// </summary>
public sealed record InboxDiscoveryDto(
    string Exchange,
    string Queue,
    IReadOnlyList<string> MessageTypes);

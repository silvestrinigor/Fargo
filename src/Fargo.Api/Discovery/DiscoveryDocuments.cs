using Fargo.Api.Versioning;
using Fargo.Application.Inbox;
using Fargo.Application.IntegrationEvents;
using Fargo.Infrastructure.Messaging;
using Fargo.Realtime.Contracts;
using System.Reflection;

namespace Fargo.Api.Discovery;

internal static class DiscoveryDocuments
{
    public static FargoDiscoveryDocument CreatePublic(DiscoveryOptions options, Uri requestBaseUrl, Func<string> realtimeStatus)
    {
        var realtime = options.Realtime.Url is { } realtimeUrl
            ? new FargoDiscoveredRealtimeService(realtimeUrl, FargoRealtimeHub.Path, realtimeStatus())
            : null;

        return new FargoDiscoveryDocument(
            new FargoDiscoveryServices(new FargoDiscoveredService(options.Api.Url ?? requestBaseUrl), realtime));
    }

    public static ServerDiscoveryDto CreateServer(string version, RabbitMqEventOptions events, InboxOptions inbox)
        => new(
            new ServerInfoDto(version, [FargoVersionedEndpointRouteBuilderExtensions.V1.ToString()]),
            new IntegrationEventsDiscoveryDto(
                events.ExchangeName,
                IntegrationEventMessage.SchemaVersion,
                ConstantsOf(typeof(IntegrationEntityTypes))),
            new InboxDiscoveryDto(inbox.Exchange, inbox.Queue, ConstantsOf(typeof(InboxMessageTypes))));

    public static string ServerVersion { get; } =
        typeof(DiscoveryDocuments).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(DiscoveryDocuments).Assembly.GetName().Version?.ToString()
        ?? "unknown";

    /// <summary>
    /// The values of the string constants of <paramref name="type"/>, so a new constant is listed without a change here.
    /// </summary>
    internal static IReadOnlyList<string> ConstantsOf(Type type)
        => type
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .Distinct()
            .ToList();
}

using Fargo.Cli.Authentication;
using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Discovery;
using Fargo.Realtime.Contracts;
using System.CommandLine;
using System.Text.Json;

namespace Fargo.Cli.Commands.Server;

public sealed class ServerCommand : Command
{
    public ServerCommand(FargoApiClient client, FargoDiscoveryClient discoveryClient, ActiveServerContext activeServer)
        : base("server", "Show what the Fargo server announces about itself.")
    {
        Add(new ServerInfoCommand(client, discoveryClient, activeServer));
    }
}

public sealed class ServerInfoCommand : Command
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public ServerInfoCommand(FargoApiClient client, FargoDiscoveryClient discoveryClient, ActiveServerContext activeServer)
        : base("info", """
            Show the services the server announces: the API and the real-time service.

            The server answers without a login. The real-time status is the one the API saw last,
            up to 30 seconds ago. With --messaging, also show the names an integrator needs to
            exchange messages with the server (needs a login).

            Examples:
              fargo server info
              fargo server info --json
              fargo server info --messaging
              fargo --server https://fargo.example.com server info
            """)
    {
        var jsonOption = new Option<bool>("--json")
        {
            Description = "Write the documents as JSON."
        };

        var messagingOption = new Option<bool>("--messaging")
        {
            Description = "Also show the messaging names (integration events and inbox). Requires a login."
        };

        Add(jsonOption);
        Add(messagingOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var json = parseResult.GetValue(jsonOption);
            var messaging = parseResult.GetValue(messagingOption);

            if (activeServer.Server is null)
            {
                Console.Error.WriteLine("No server is configured. Set one with 'fargo config set-server --url <url>'.");
                return 1;
            }

            FargoDiscoveryDocument document;

            try
            {
                document = await discoveryClient.GetAsync(activeServer.Server, cancellationToken);
            }
            catch (FargoDiscoveryNotSupportedException exception)
            {
                Console.Error.WriteLine(
                    $"The server at {activeServer.Server} does not support discovery (it may be an older version). {exception.Message}");
                return 1;
            }
            catch (HttpRequestException exception)
            {
                Console.Error.WriteLine($"Could not reach the server at {activeServer.Server}: {exception.Message}");
                return 1;
            }

            var messagingDocument = messaging
                ? await client.V1.Discovery.GetAsync(cancellationToken: cancellationToken)
                : null;

            if (json)
            {
                Console.WriteLine(JsonSerializer.Serialize(
                    new { document.Services, Messaging = messagingDocument },
                    JsonOptions));
                return 0;
            }

            var details = new DetailWriter()
                .Title("Server")
                .Field("API", document.Services.Api.Url);

            if (document.Services.Realtime is { } realtime)
            {
                details
                    .Field("Real-time", realtime.Url)
                    .Field("Real-time hub", realtime.HubPath)
                    .Field("Real-time status", realtime.Status);
            }
            else
            {
                details.Field("Real-time", "(none: this deployment has no real-time service)");
            }

            details.Write();

            if (messagingDocument is not null)
            {
                Console.WriteLine();

                new DetailWriter()
                    .Title("Messaging")
                    .Field("Server version", messagingDocument.Server?.Version)
                    .Field("Events exchange", messagingDocument.Events?.Exchange)
                    .Field("Events schema version", messagingDocument.Events?.SchemaVersion)
                    .Field("Event entity types", string.Join(", ", messagingDocument.Events?.EntityTypes ?? []))
                    .Field("Inbox exchange", messagingDocument.Inbox?.Exchange)
                    .Field("Inbox queue", messagingDocument.Inbox?.Queue)
                    .Field("Inbox message types", string.Join(", ", messagingDocument.Inbox?.MessageTypes ?? []))
                    .Write();
            }

            return 0;
        });
    }
}

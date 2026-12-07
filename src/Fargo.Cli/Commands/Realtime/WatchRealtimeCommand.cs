using Fargo.Cli.Authentication;
using Fargo.Cli.Commands.Config;
using Fargo.Cli.Configurations;
using Fargo.Cli.ErrorHandling;
using Fargo.Client.Authentication;
using Fargo.Client.Realtime;
using Fargo.Realtime.Contracts;
using System.CommandLine;
using System.Net;

namespace Fargo.Cli.Commands.Realtime;

public sealed class WatchRealtimeCommand : Command
{
    public WatchRealtimeCommand(
        IFargoCliConfigurationStore configurationStore,
        FargoTokenRefresher tokenRefresher,
        ITokenStore tokenStore,
        RealtimeAddressResolver addressResolver,
        ActiveServerContext activeServer)
        : base("watch", """
            Print each change, as it happens, to the entities your user can read.

            Connects to the Fargo real-time service and keeps running until Ctrl+C.
            The service address is --realtime-server, else the one set with
            'fargo config set-realtime-server', else the one the server announces
            (see 'fargo server info').
            Only changes to entities in partitions you can access are shown:
            articles (including stock changes), items, users, user groups,
            service accounts and partitions.

            Each change is shown as a block with what the real-time service sent:
            when it happened, the event type (such as item.moved or
            user.permissions-changed), the entity's name, the entity type, the
            entity GUID, the kind of change, the GUID of the user or service
            account that made it, and details such as the changed fields or the
            containers of a move. The service sends the name and the details only
            when your user may read them. Nothing is read from the API.

            Changes are written to standard output; connection messages go to
            standard error, so --json output can be piped. Changes made while the
            connection is down are not replayed.

            The access token is refreshed automatically while watching. Requires
            a logged-in session ('fargo identity login') or --username/--password.

            Examples:
              fargo realtime watch
              fargo realtime watch --json
              fargo realtime watch --realtime-server https://localhost:7571
            """)
    {
        var realtimeServerOption = new Option<string?>("--realtime-server")
        {
            Description = "The real-time service URL. Defaults to the configured one, else the one the server announces."
        };

        var jsonOption = new Option<bool>("--json")
        {
            Description = "Write each change as a single-line JSON object."
        };

        Add(realtimeServerOption);
        Add(jsonOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var realtimeServerValue = parseResult.GetValue(realtimeServerOption);
            var json = parseResult.GetValue(jsonOption);

            Uri? optionServer = null;

            if (realtimeServerValue is not null)
            {
                if (!RealtimeServerUrl.TryParse(realtimeServerValue, out var parsed))
                {
                    Console.Error.WriteLine(
                        $"Invalid real-time server URL: '{realtimeServerValue}'. Provide an absolute http or https URL.");
                    return 1;
                }

                optionServer = parsed;
            }

            var address = await addressResolver.ResolveAsync(
                optionServer,
                configurationStore.Load().RealtimeServer,
                activeServer.Server,
                cancellationToken);

            if (address.Url is not { } realtimeServer)
            {
                Console.Error.WriteLine(address.Error);
                return 1;
            }

            if (address.Status == FargoDiscovery.Statuses.Down)
            {
                // The status can be 30 seconds old, so try anyway.
                Console.Error.WriteLine(
                    $"The server reports the real-time service at {realtimeServer} as down. Trying to connect anyway...");
            }
            if (await tokenStore.GetAsync(cancellationToken) is null)
            {
                Console.Error.WriteLine(
                    "Not logged in. Run 'fargo identity login' first, or pass --username and --password.");
                return 1;
            }

            // A watch can outlive the access token: the real-time service then
            // closes the connection, and the reconnect needs a fresh token. So
            // this command refreshes before expiry; other commands refresh once
            // at startup.
            var tokenSource = new RefreshingAccessTokenSource(tokenRefresher, tokenStore);

            await using var client = new FargoRealtimeClient(
                new FargoRealtimeClientOptions { RealtimeBaseAddress = realtimeServer },
                new DelegateRealtimeAccessTokenProvider(tokenSource.GetAccessTokenAsync));

            var output = new Lock();

            client.EntityChanged += notification =>
            {
                var line = json
                    ? RealtimeEventWriter.FormatJson(notification)
                    : RealtimeEventWriter.FormatText(notification);

                lock (output)
                {
                    Console.Out.WriteLine(line);

                    if (!json)
                    {
                        // A block spans several lines: leave a blank one between changes.
                        Console.Out.WriteLine();
                    }

                    Console.Out.Flush();
                }

                return Task.CompletedTask;
            };

            client.Reconnecting += _ =>
            {
                Console.Error.WriteLine("Connection lost; reconnecting...");
                return Task.CompletedTask;
            };

            client.Resynchronized += () =>
            {
                Console.Error.WriteLine("Reconnected. Changes made while disconnected were not received.");
                return Task.CompletedTask;
            };

            try
            {
                await client.StartAsync(cancellationToken);
            }
            catch (HttpRequestException exception) when (
                exception.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                Console.Error.WriteLine(
                    "The real-time service rejected your session. Run 'fargo identity login' and try again.");
                ApiErrorReporter.WriteVerboseDiagnostics(exception);
                return 1;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested && IsConnectivityError(exception))
            {
                Console.Error.WriteLine(
                    $"Could not connect to the real-time service at {client.HubUri}. Make sure it is running "
                    + "and the address is correct (check 'fargo config show' or pass --realtime-server <url>).");
                ApiErrorReporter.WriteVerboseDiagnostics(exception);
                return 1;
            }

            Console.Error.WriteLine($"Watching {client.HubUri}. Press Ctrl+C to stop.");

            try
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Ctrl+C: the normal way to end a watch.
            }

            await client.StopAsync(CancellationToken.None);

            Console.Error.WriteLine("Stopped.");

            return 0;
        });
    }

    private static bool IsConnectivityError(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is HttpRequestException or System.Net.Sockets.SocketException or IOException
                or TimeoutException or TaskCanceledException)
            {
                return true;
            }
        }

        return false;
    }
}

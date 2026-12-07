using Fargo.Cli.Configurations;
using Fargo.Cli.Output;
using System.CommandLine;

namespace Fargo.Cli.Commands.Config;

public sealed class ClearRealtimeServerCommand : Command
{
    public ClearRealtimeServerCommand(IFargoCliConfigurationStore configurationStore)
        : base("clear-realtime-server", """
            Remove the configured real-time service URL, so the CLI finds it from the server again.

            Without a configured URL, 'fargo realtime watch' asks the server where the real-time
            service is (see 'fargo server info').

            Examples:
              fargo config clear-realtime-server
            """)
    {
        SetAction(parseResult =>
        {
            var configuration = configurationStore.Load();

            configuration.RealtimeServer = null;

            configurationStore.Save(configuration);

            StatusWriter.Success("Real-time server URL cleared. It is now found from the server.");

            return 0;
        });
    }
}

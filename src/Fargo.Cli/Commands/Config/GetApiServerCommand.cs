using Fargo.Cli.Configurations;
using System.CommandLine;

namespace Fargo.Cli.Commands.Config;

public sealed class GetApiServerCommand : Command
{
    public GetApiServerCommand(IFargoCliConfigurationStore configurationStore)
        : base("get-api-server", """
            Print the configured default Fargo API URL.

            Examples:
              fargo config get-api-server
            """)
    {
        SetAction(parseResult =>
        {
            var configuration = configurationStore.Load();

            Console.WriteLine(configuration.ApiServer);

            return 0;
        });
    }
}

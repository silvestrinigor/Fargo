using Fargo.Cli.Configurations;
using System.CommandLine;

namespace Fargo.Cli.Commands.Config;

public sealed class ConfigCommand : Command
{
    public ConfigCommand(IFargoCliConfigurationStore configurationStore)
        : base("config", "Manage CLI configuration (the API URL this CLI connects to, and the real-time service URL).")
    {
        Add(new SetApiServerCommand(configurationStore));

        Add(new GetApiServerCommand(configurationStore));

        Add(new SetRealtimeServerCommand(configurationStore));

        Add(new GetRealtimeServerCommand(configurationStore));

        Add(new ClearRealtimeServerCommand(configurationStore));

        Add(new ShowConfigCommand(configurationStore));
    }
}

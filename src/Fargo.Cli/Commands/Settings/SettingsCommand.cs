using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Settings;

public sealed class SettingsCommand : Command
{
    public SettingsCommand(FargoApiClient client)
        : base("setting", "View and change run-time settings: how long events and audit logs are kept.")
    {
        Add(new ListSettingsCommand(client));

        Add(new SetSettingCommand(client));
    }
}

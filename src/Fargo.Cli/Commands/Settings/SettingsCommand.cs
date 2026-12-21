using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Settings;

public sealed class SettingsCommand : Command
{
    public SettingsCommand(FargoApiClient client)
        : base("setting", "View and change system retention and integration-event publication settings.")
    {
        Add(new ListSettingsCommand(client));

        Add(new SetSettingCommand(client));

        Add(new ListEventPublicationCommand(client));

        Add(new SetEventPublicationCommand(client));
    }
}

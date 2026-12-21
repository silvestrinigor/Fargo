using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Settings;

public sealed class ListEventPublicationCommand : Command
{
    public ListEventPublicationCommand(FargoApiClient client)
        : base("list-event-publication", "List every integration event type and whether new events are published.")
    {
        SetAction(async (_, cancellationToken) =>
        {
            var settings = await client.V1.System.Settings.EventPublication.GetAsync(cancellationToken: cancellationToken);

            new TableWriter<EventPublicationSettingDto>()
                .Column("EVENT TYPE", x => x.EventType)
                .Column("PUBLISHED", x => x.IsEnabled is true ? "yes" : "no")
                .Column("UPDATED AT", x => x.UpdatedAt?.ToString("u"))
                .Column("UPDATED BY", x => x.UpdatedByActorGuid?.ToString())
                .EmptyMessage("No integration event types are available.")
                .Write(settings);

            return 0;
        });
    }
}

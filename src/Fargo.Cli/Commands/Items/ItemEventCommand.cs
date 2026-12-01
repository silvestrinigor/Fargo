using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class ItemEventCommand : Command
{
    public ItemEventCommand(FargoApiClient client)
        : base("event", "Record and query item events - stock changes for event-tracked articles. Events are append-only: they are never edited or deleted.")
    {
        Add(new ListItemEventsCommand(client));
        Add(new CreateItemEventCommand(client));
        Add(new DeleteItemEventCommand(client));
        Add(new MoveItemEventCommand(client));
    }
}

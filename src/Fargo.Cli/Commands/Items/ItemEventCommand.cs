using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class ItemEventCommand : Command
{
    public ItemEventCommand(FargoApiClient client)
        : base("event", "Record and query item events - stock changes for event-tracked articles. Events are append-only: the API never edits or deletes them; only event retention, when set, compacts old ones into opening balances.")
    {
        Add(new ListItemEventsCommand(client));
        Add(new CreateItemEventCommand(client));
        Add(new DeleteItemEventCommand(client));
        Add(new MoveItemEventCommand(client));
        Add(new LostItemEventCommand(client));
        Add(new FoundItemEventCommand(client));
    }
}

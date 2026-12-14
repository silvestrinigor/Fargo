using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class StockEventCommand : Command
{
    public StockEventCommand(FargoApiClient client)
        : base("event", "Record stock changes of event-tracked articles. Each event belongs to the container that holds the stock, so reading it needs access to that container; list them with 'fargo item item-events'. Events are append-only: the API never edits or deletes them; only event retention, when set, compacts old ones into opening balances.")
    {
        Add(new AddStockEventCommand(client));

        Add(new RemoveStockEventCommand(client));

        Add(new MoveStockEventCommand(client));

        Add(new LostStockEventCommand(client));

        Add(new FoundStockEventCommand(client));

        Add(new AssembleStockEventCommand(client));

        Add(new DisassembleStockEventCommand(client));
    }
}

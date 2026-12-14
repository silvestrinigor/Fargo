using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Stock;

public sealed class StockCommand : Command
{
    public StockCommand(FargoApiClient client)
        : base("stock", "Record and list the stock of event-tracked articles. Each event belongs to the container that holds the stock, so reading it needs access to that container; list them with 'fargo stock list'. Events are append-only: the API never edits or deletes them; only event retention, when set, compacts old ones into opening balances.")
    {
        Add(new AddStockEventCommand(client));

        Add(new RemoveStockEventCommand(client));

        Add(new MoveStockEventCommand(client));

        Add(new LostStockEventCommand(client));

        Add(new FoundStockEventCommand(client));

        Add(new AssembleStockEventCommand(client));

        Add(new DisassembleStockEventCommand(client));

        Add(new ListStockEventsCommand(client));
    }
}

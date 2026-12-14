using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class ArticleItemEventCommand : Command
{
    public ArticleItemEventCommand(FargoApiClient client)
        : base("event", "Record and query item events - stock changes for event-tracked articles. Events are append-only: the API never edits or deletes them; only event retention, when set, compacts old ones into opening balances.")
    {
        Add(new ListArticleItemEventsCommand(client));

        Add(new CreateArticleItemEventCommand(client));

        Add(new DeleteArticleItemEventCommand(client));

        Add(new MoveArticleItemEventCommand(client));

        Add(new LostArticleItemEventCommand(client));

        Add(new FoundArticleItemEventCommand(client));

        Add(new AssembleArticleItemEventCommand(client));

        Add(new DisassembleArticleItemEventCommand(client));
    }
}

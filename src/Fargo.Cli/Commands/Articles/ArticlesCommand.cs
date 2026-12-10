using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

public sealed class ArticlesCommand : Command
{
    public ArticlesCommand(FargoApiClient client)
        : base("article", "Manage articles - the catalog of product definitions.")
    {
        Add(new ListArticlesCommand(client));

        Add(new TreeArticlesCommand(client));

        Add(new GetArticleCommand(client));

        Add(new GetArticleByExternalIdCommand(client));

        Add(new ArticleInventoryCommand(client));

        Add(new ArticleCreateCommand(client));

        Add(new DeleteArticleCommand(client));

        Add(new DeleteArticleByExternalIdCommand(client));

        Add(new UpdateArticleCommand(client));

        Add(new UpdateArticleByExternalIdCommand(client));

        Add(new SetArticleActiveCommand(client));

        Add(new SetArticlePartitionsCommand(client));

        Add(new AssembleArticleCommand(client));

        Add(new DisassembleArticleCommand(client));

        Add(new ListArticleEventsCommand(client));
    }
}

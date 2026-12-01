using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

public sealed class SetArticleActiveCommand : Command
{
    public SetArticleActiveCommand(FargoApiClient client)
        : base("set-active", """
            Activate or deactivate an article.

            An inactive article cannot get new items or new stock events, cannot be the
            source of a variation, pack or kit, and cannot be added to a container's
            allowed articles or to a supply order. Its existing items and stock stay and
            can still be moved and deleted.

            This is a separate operation from update and requires the ActivateArticle
            permission.

            Examples:
              fargo article set-active 11111111-1111-1111-1111-111111111111 false
              fargo article set-active 11111111-1111-1111-1111-111111111111 true
            """)
    {
        var guidArgument = new Argument<Guid>("guid")
        {
            Description = "The article GUID."
        };

        var activeArgument = new Argument<bool>("active")
        {
            Description = "true to activate, false to deactivate."
        };

        Add(guidArgument);
        Add(activeArgument);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var guid = parseResult.GetValue(guidArgument);
            var active = parseResult.GetValue(activeArgument);

            await client.V1.Articles[guid.ToString()].IsActive.PutAsync(
                new ActiveStateDto { IsActive = active },
                cancellationToken: cancellationToken);

            StatusWriter.Success(active ? "Article activated." : "Article deactivated.", ("GUID", guid.ToString()));

            return 0;
        });
    }
}
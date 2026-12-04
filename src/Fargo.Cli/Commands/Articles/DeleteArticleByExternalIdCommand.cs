using Fargo.Cli.Output;
using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

public sealed class DeleteArticleByExternalIdCommand : Command
{
    public DeleteArticleByExternalIdCommand(FargoApiClient client)
        : base("delete-by-external-id", """
            Delete an article addressed by its external id.

            Examples:
              fargo article delete-by-external-id 1234567890128
            """)
    {
        var externalIdArgument = new Argument<string>("external-id")
        {
            Description = "The external id of the article (e.g. 1234567890128)."
        };

        Add(externalIdArgument);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var externalId = parseResult.GetValue(externalIdArgument)!;

            var article = await client.V1.Articles.ExternalId[externalId].GetAsync(cancellationToken: cancellationToken);

            if (article?.Guid is not { } guid)
            {
                Console.Error.WriteLine("Article not found.");
                return 1;
            }

            await client.V1.Articles[guid.ToString()].DeleteAsync(cancellationToken: cancellationToken);

            StatusWriter.Success("Article deleted.", ("External id", externalId));

            return 0;
        });
    }
}

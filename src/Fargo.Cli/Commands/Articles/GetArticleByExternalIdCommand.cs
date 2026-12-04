using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

public sealed class GetArticleByExternalIdCommand : Command
{
    public GetArticleByExternalIdCommand(FargoApiClient client)
        : base("get-by-external-id", """
            Look up a single article by its external id.

            The external id is the identifier another system uses for the article, such as a barcode.

            Examples:
              fargo article get-by-external-id 1234567890128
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

            if (article is null)
            {
                Console.Error.WriteLine("Article not found.");
                return 1;
            }

            ArticleDetailRenderer.Write(article);

            return 0;
        });
    }
}

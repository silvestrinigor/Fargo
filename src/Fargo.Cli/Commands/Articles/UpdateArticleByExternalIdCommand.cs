using Fargo.Cli.Output;
using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

public sealed class UpdateArticleByExternalIdCommand : Command
{
    public UpdateArticleByExternalIdCommand(FargoApiClient client)
        : base("update-by-external-id", """
            Update an existing article addressed by its external id. Only the
            options you pass are changed.

            Measures are written as a number followed by a unit, e.g. '2.5kg'.

            Examples:
              fargo article update-by-external-id 1234567890128 --name "New name"
              fargo article update-by-external-id 1234567890128 --mass 3kg --remove-shelf-life
            """)
    {
        var externalIdArgument = new Argument<string>("external-id")
        {
            Description = "The external id of the article (e.g. 1234567890128)."
        };

        var options = new ArticleUpdateOptions();

        Add(externalIdArgument);
        options.AddTo(this);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var externalId = parseResult.GetValue(externalIdArgument)!;

            Client.Models.ArticleUpdateDto dto;
            try
            {
                dto = options.Build(parseResult);
            }
            catch (FormatException ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }

            var article = await client.V1.Articles.ExternalId[externalId].GetAsync(cancellationToken: cancellationToken);

            if (article?.Guid is not { } guid)
            {
                Console.Error.WriteLine("Article not found.");
                return 1;
            }

            await client.V1.Articles[guid.ToString()].PatchAsync(dto, cancellationToken: cancellationToken);

            StatusWriter.Success("Article updated.", ("External id", externalId));

            return 0;
        });
    }
}

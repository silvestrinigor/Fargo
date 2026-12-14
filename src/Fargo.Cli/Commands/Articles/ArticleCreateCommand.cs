using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

/// <summary>
/// The <c>article create</c> command group: one subcommand per article kind, each posting to its
/// own typed endpoint.
/// </summary>
public sealed class ArticleCreateCommand : Command
{
    public ArticleCreateCommand(FargoApiClient client)
        : base("create", """
            Create a new article. Pick the subcommand for the kind you want:
              default   : a plain article
              variation : a variation of another article
              pack      : a number of units of another article
              kit       : a predefined set of components
              container : an article that can hold other articles

            Every subcommand takes --name and the common options (--description,
            --shelf-life, --unit-value-score, --color, --mass, --length-x,
            --length-y, --length-z, --external-id, --partitions). Run a subcommand
            with --help for its own options.

            Measures are written as a number followed by a unit, e.g. '2.5kg' or
            '10cm'. Units are standard abbreviations (mass: g, kg, mg, lb, oz;
            length: mm, cm, m, in, ft).

            Examples:
              fargo article create default --name "Widget"
              fargo article create default --name "Bulk sand" --tracking-mode event
              fargo article create variation --name "Blue Widget" \
                --from 11111111-1111-1111-1111-111111111111
              fargo article create pack --name "6-pack" \
                --from 11111111-1111-1111-1111-111111111111 --quantity 6
              fargo article create kit --name "Bundle" \
                --component 11111111-1111-1111-1111-111111111111:2 \
                --component 22222222-2222-2222-2222-222222222222
              fargo article create container --name "Crate" --max-mass 25kg \
                --allowed-article 11111111-1111-1111-1111-111111111111:10
            """)
    {
        Add(new ArticleCreateDefaultCommand(client));

        Add(new ArticleCreateVariationCommand(client));

        Add(new ArticleCreatePackCommand(client));

        Add(new ArticleCreateKitCommand(client));

        Add(new ArticleCreateContainerCommand(client));
    }
}

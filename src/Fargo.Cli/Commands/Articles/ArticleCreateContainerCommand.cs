using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

/// <summary>
/// Creates a container article via <c>POST /v1/articles/container</c>. Containers are always
/// entity-tracked, so this subcommand offers no <c>--tracking-mode</c>.
/// </summary>
public sealed class ArticleCreateContainerCommand : Command
{
    public ArticleCreateContainerCommand(FargoApiClient client)
        : base("container", """
            Create a container article. Containers are always entity-tracked.

            Container allowed articles are written as '<article-guid>' or
            '<article-guid>:<max-quantity>' and the option may be repeated; when
            any are given, only those articles may be placed in the container. A
            max quantity is optional and only valid for an entity-tracked article.

            Examples:
              fargo article create container --name "Case" --max-mass 25kg
              fargo article create container --name "Crate" \
                --allowed-article 11111111-1111-1111-1111-111111111111:10 \
                --allowed-article 22222222-2222-2222-2222-222222222222:5
            """)
    {
        var common = new ArticleCommonCreateOptions();
        common.AddTo(this);

        var maxMassOption = new Option<string?>("--max-mass")
        {
            Description =
                "Maximum mass the container can hold, as value+unit, e.g. '25kg'. "
                + "Units: mg, g, kg, t, oz, lb (any case)."
        };

        var maxVolumeOption = new Option<string?>("--max-volume")
        {
            Description =
                "Maximum volume the container can use, as value+unit, e.g. '2m3'. Units: mm3, cm3, m3, in3, ft3 (any case). "
                + "It is compared with the sum of the volumes (its three dimensions multiplied) of what is directly inside."
        };

        var allowedArticleOption = new Option<string[]?>("--allowed-article")
        {
            Description =
                "Article allowed inside the container as '<article-guid>' or "
                + "'<article-guid>:<max-quantity>'. Repeat the option for multiple allowed "
                + "articles. When one or more are given, only those articles may be inserted "
                + "into the container. The maximum quantity is optional and may only be set "
                + "for an entity-tracked article.",
            AllowMultipleArgumentsPerToken = true
        };

        Add(maxMassOption);

        Add(maxVolumeOption);

        Add(allowedArticleOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var values = common.Parse(parseResult);
            var maxMass = parseResult.GetValue(maxMassOption);
            var maxVolume = parseResult.GetValue(maxVolumeOption);
            var allowedArticles = parseResult.GetValue(allowedArticleOption);

            var dto = new ArticleCreateContainerDto
            {
                Name = values.Name,
                Description = values.Description,
                ShelfLife = values.ShelfLife,
                UnitValueScore = values.UnitValueScore,
                Color = values.Color,
                PartitionsToAdd = values.PartitionsToAdd
            };

            try
            {
                if (values.Mass is not null)
                {
                    var (value, unit) = MeasureParser.ParseMeasure(values.Mass, "--mass");
                    dto.Mass = new ArticleCreateContainerDto_mass { Value = value, Unit = unit };
                }

                var dimension = ArticleCommonCreateOptions.BuildDimension(values.LengthX, values.LengthY, values.LengthZ);
                if (dimension is not null)
                {
                    dto.Dimension = dimension;
                }

                if (!string.IsNullOrWhiteSpace(values.ExternalId))
                {
                    dto.ExternalId = values.ExternalId;
                }

                if (maxMass is not null)
                {
                    var (value, unit) = MeasureParser.ParseMeasure(maxMass, "--max-mass");
                    dto.MaxMass = new ArticleCreateContainerDto_maxMass { Value = value, Unit = unit };
                }

                if (maxVolume is not null)
                {
                    var (value, unit) = MeasureParser.ParseMeasure(maxVolume, "--max-volume");
                    dto.MaxVolume = new ArticleCreateContainerDto_maxVolume { Value = value, Unit = unit };
                }

                if (allowedArticles is { Length: > 0 })
                {
                    dto.AllowedArticles = [.. allowedArticles
                        .Select(token =>
                        {
                            var (articleGuid, maxQuantity) = MeasureParser.ParseAllowedArticle(token);
                            return new ArticleContainerAllowedArticleDto
                            {
                                ArticleGuid = articleGuid,
                                MaxQuantity = maxQuantity is { } q
                                    ? new ArticleContainerAllowedArticleDto.ArticleContainerAllowedArticleDto_maxQuantity { Double = q }
                                    : null
                            };
                        })];
                }
            }
            catch (FormatException ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }

            var guid = await client.V1.Articles.Container.PostAsync(dto, cancellationToken: cancellationToken);

            StatusWriter.Success(
                "Article created.",
                ("GUID", guid?.ToString()),
                ("Name", values.Name));

            return 0;
        });
    }
}

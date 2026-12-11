using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

/// <summary>
/// Creates a variation of another article via <c>POST /v1/articles/variation</c>.
/// </summary>
public sealed class ArticleCreateVariationCommand : Command
{
    public ArticleCreateVariationCommand(FargoApiClient client)
        : base("variation", """
            Create a variation of another article. The variation is tracked like its source.

            Examples:
              fargo article create variation --name "Blue Widget" \
                --from 11111111-1111-1111-1111-111111111111
            """)
    {
        var common = new ArticleCommonCreateOptions();
        common.AddTo(this);

        var fromOption = new Option<Guid>("--from")
        {
            Description = "GUID of the source article this variation is created from.",
            Required = true
        };

        Add(fromOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var values = common.Parse(parseResult);
            var from = parseResult.GetValue(fromOption);

            var dto = new ArticleCreateVariationDto
            {
                Name = values.Name,
                FromArticleGuid = from,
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
                    dto.Mass = new ArticleCreateVariationDto_mass { Value = value, Unit = unit };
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
            }
            catch (FormatException ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }

            var guid = await client.V1.Articles.Variation.PostAsync(dto, cancellationToken: cancellationToken);

            StatusWriter.Success(
                "Article created.",
                ("GUID", guid?.ToString()),
                ("Name", values.Name));

            return 0;
        });
    }
}

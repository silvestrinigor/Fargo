using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

/// <summary>
/// Creates a pack of another article via <c>POST /v1/articles/pack</c>.
/// </summary>
public sealed class ArticleCreatePackCommand : Command
{
    public ArticleCreatePackCommand(FargoApiClient client)
        : base("pack", """
            Create a pack: a number of units of one other article. The pack is tracked like its source.

            Examples:
              fargo article create pack --name "6-pack" \
                --from 11111111-1111-1111-1111-111111111111 --quantity 6
            """)
    {
        var common = new ArticleCommonCreateOptions();
        common.AddTo(this);

        var fromOption = new Option<Guid>("--from")
        {
            Description = "GUID of the source article this pack is composed of.",
            Required = true
        };

        var quantityOption = new Option<double>("--quantity")
        {
            Description = "Quantity of the source article contained in the pack.",
            Required = true
        };

        Add(fromOption);

        Add(quantityOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var values = common.Parse(parseResult);
            var from = parseResult.GetValue(fromOption);
            var quantity = parseResult.GetValue(quantityOption);

            var dto = new ArticleCreatePackDto
            {
                Name = values.Name,
                FromArticleGuid = from,
                Quantity = new Scalar { Double = quantity },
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
                    dto.Mass = new ArticleCreatePackDto_mass { Value = value, Unit = unit };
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

            var guid = await client.V1.Articles.Pack.PostAsync(dto, cancellationToken: cancellationToken);

            StatusWriter.Success(
                "Article created.",
                ("GUID", guid?.ToString()),
                ("Name", values.Name));

            return 0;
        });
    }
}

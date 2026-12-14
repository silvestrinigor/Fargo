using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

/// <summary>
/// Creates a kit of components via <c>POST /v1/articles/kit</c>.
/// </summary>
public sealed class ArticleCreateKitCommand : Command
{
    public ArticleCreateKitCommand(FargoApiClient client)
        : base("kit", """
            Create a kit: a predefined set of components, each with a quantity. The kit is
            tracked like its components, which must all share one tracking mode.

            Kit components are written as '<article-guid>' or
            '<article-guid>:<quantity>' and the option may be repeated.

            Examples:
              fargo article create kit --name "Bundle" \
                --component 11111111-1111-1111-1111-111111111111:2 \
                --component 22222222-2222-2222-2222-222222222222
            """)
    {
        var common = new ArticleCommonCreateOptions();
        common.AddTo(this);

        var componentOption = new Option<string[]>("--component")
        {
            Description =
                "Kit component as '<article-guid>' or '<article-guid>:<quantity>'. "
                + "Repeat the option for multiple components.",
            Required = true,
            AllowMultipleArgumentsPerToken = true
        };

        Add(componentOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var values = common.Parse(parseResult);
            var components = parseResult.GetValue(componentOption)!;

            var dto = new ArticleCreateKitDto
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
                    dto.Mass = new ArticleCreateKitDto_mass { Value = value, Unit = unit };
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

                dto.KitComponents = [.. components
                    .Select(token =>
                    {
                        var (articleGuid, quantity) = MeasureParser.ParseKitComponent(token);
                        return new ArticleKitComponentDto
                        {
                            ArticleGuid = articleGuid,
                            Quantity = quantity is { } q ? new Scalar { Double = q } : null
                        };
                    })];
            }
            catch (FormatException ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }

            var guid = await client.V1.Articles.Kit.PostAsync(dto, cancellationToken: cancellationToken);

            StatusWriter.Success(
                "Article created.",
                ("GUID", guid?.ToString()),
                ("Name", values.Name));

            return 0;
        });
    }
}

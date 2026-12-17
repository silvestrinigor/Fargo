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
    // Mirrors the server's ArticleTrackingMode enum numeric values.
    private const int TrackingModeEntity = 1;
    private const int TrackingModeEvent = 2;

    public ArticleCreatePackCommand(FargoApiClient client)
        : base("pack", """
            Create a pack: a number of units of one other article. The pack follows its source's tracking mode unless --tracking-mode is given.

            Examples:
              fargo article create pack --name "6-pack" \
                --from 11111111-1111-1111-1111-111111111111 --quantity 6

              fargo article create pack --name "Case of 10000" --tracking-mode entity \
                --from 11111111-1111-1111-1111-111111111111 --quantity 10000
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

        var trackingModeOption = new Option<string?>("--tracking-mode")
        {
            Description =
                "The pack's tracking mode. Omit to follow the source. The only other value "
                + "allowed is 'entity' for a pack of an 'event'-tracked source, which converts "
                + "bulk event stock into a countable pack item."
        };

        Add(fromOption);

        Add(quantityOption);

        Add(trackingModeOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var values = common.Parse(parseResult);
            var from = parseResult.GetValue(fromOption);
            var quantity = parseResult.GetValue(quantityOption);
            var trackingModeRaw = parseResult.GetValue(trackingModeOption);

            int? trackingMode;
            try
            {
                trackingMode = ParseTrackingMode(trackingModeRaw);
            }
            catch (FormatException ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }

            var dto = new ArticleCreatePackDto
            {
                Name = values.Name,
                FromArticleGuid = from,
                Quantity = new Scalar { Double = quantity },
                TrackingMode = trackingMode,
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
                    dto.Mass = MeasureParser.Measure(values.Mass, "--mass");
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

    private static int? ParseTrackingMode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return raw.Trim().ToLowerInvariant() switch
        {
            "entity" => TrackingModeEntity,
            "event" => TrackingModeEvent,
            _ => throw new FormatException(
                $"Invalid --tracking-mode '{raw}'. Expected 'entity' or 'event'."),
        };
    }
}

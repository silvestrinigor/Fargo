using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

/// <summary>
/// Creates a plain (default) article via <c>POST /v1/articles</c>.
/// </summary>
public sealed class ArticleCreateDefaultCommand : Command
{
    // Mirrors the server's ArticleTrackingMode enum numeric values.
    private const int TrackingModeEntity = 1;
    private const int TrackingModeEvent = 2;

    public ArticleCreateDefaultCommand(FargoApiClient client)
        : base("default", """
            Create a plain (default) article.

            Examples:
              fargo article create default --name "Widget"
              fargo article create default --name "Widget" --mass 2.5kg --length-x 10cm --length-y 5cm --length-z 2cm
              fargo article create default --name "Widget" --unit-value-score 7
              fargo article create default --name "Widget" --external-id 1234567890128
              fargo article create default --name "Bulk sand" --tracking-mode event
            """)
    {
        var common = new ArticleCommonCreateOptions();
        common.AddTo(this);

        var trackingModeOption = new Option<string?>("--tracking-mode")
        {
            Description =
                "How the article's stock is tracked: 'entity' (each unit is an "
                + "individual item; the default) or 'event' (aggregate quantities "
                + "recorded as movement events)."
        };

        Add(trackingModeOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var values = common.Parse(parseResult);
            var trackingModeRaw = parseResult.GetValue(trackingModeOption);

            // Omitted means null: the server defaults to entity-tracked.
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

            var dto = new ArticleCreateDto
            {
                Name = values.Name,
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
                    var (value, unit) = MeasureParser.ParseMeasure(values.Mass, "--mass");
                    dto.Mass = new ArticleCreateDto_mass { Value = value, Unit = unit };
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

            var guid = await client.V1.Articles.PostAsync(dto, cancellationToken: cancellationToken);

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

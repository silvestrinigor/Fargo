using Fargo.Cli.Output;
using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

public sealed class ArticleInventoryCommand : Command
{
    public ArticleInventoryCommand(FargoApiClient client)
        : base("inventory", """
            Show the inventory of an article: the active stock, the lost stock, and the
            mass and volume of each.

            Lost counts lost items, lost event-tracked stock, and everything inside a lost
            container below the container you ask about. The container you ask about is
            never considered lost, so a lost container shows its own contents as active.
            The mass and volume are the stock times the article's mass and volume, and are
            left out when the article has none.

            Pass --at to reconstruct the figures as they were at a specific instant,
            using the item containment history, instead of the current ones.

            Examples:
              fargo article inventory 11111111-1111-1111-1111-111111111111
              fargo article inventory 11111111-1111-1111-1111-111111111111 --include-descendants false
              fargo article inventory 11111111-1111-1111-1111-111111111111 --at 2026-03-01T12:00:00Z
            """)
    {
        var guidArgument = new Argument<Guid>("guid")
        {
            Description = "The article GUID."
        };

        var containersOption = new Option<Guid[]?>("--containers")
        {
            Description = "Limit inventory to these container item GUIDs (space-separated).",
            AllowMultipleArgumentsPerToken = true
        };

        var includeDescendantsOption = new Option<bool>("--include-descendants")
        {
            Description = "Include items in nested containers. Defaults to true.",
            DefaultValueFactory = _ => true
        };

        var atOption = new Option<DateTimeOffset?>("--at")
        {
            Description = "Instant (ISO 8601, e.g. 2026-03-01T12:00:00Z) at which to evaluate the inventory. Defaults to now."
        };

        Add(guidArgument);

        Add(containersOption);

        Add(includeDescendantsOption);

        Add(atOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var guid = parseResult.GetValue(guidArgument);
            var containers = parseResult.GetValue(containersOption);
            var includeDescendants = parseResult.GetValue(includeDescendantsOption);
            var at = parseResult.GetValue(atOption);

            var result = await client.V1.Articles[guid].Inventory.GetAsync(request =>
            {
                request.QueryParameters.IncludeDescendents = includeDescendants;

                if (containers is { Length: > 0 })
                {
                    request.QueryParameters.InsideItemContainerGuids =
                        [.. containers.Select(g => (Guid?)g)];
                }

                if (at.HasValue)
                {
                    request.QueryParameters.At = at.Value;
                }
            }, cancellationToken);

            if (result is null)
            {
                Console.Error.WriteLine("Article not found.");
                return 1;
            }

            var detail = new DetailWriter()
                .Title("Article inventory")
                .Field("Article", guid);

            if (at.HasValue)
            {
                detail.Field("As of", at.Value.ToString("u"));
            }

            detail
                .Field("Active", result.Active)
                .Field("Lost", result.Lost)
                .Field("Active mass", Measure(result.ActiveMass?.Value, result.ActiveMass?.Unit))
                .Field("Lost mass", Measure(result.LostMass?.Value, result.LostMass?.Unit))
                .Field("Active volume", Measure(result.ActiveVolume?.Value, result.ActiveVolume?.Unit))
                .Field("Lost volume", Measure(result.LostVolume?.Value, result.LostVolume?.Unit))
                .Write();

            return 0;
        });
    }

    private static string? Measure(double? value, string? unit)
        => value is { } number ? $"{number.ToString(System.Globalization.CultureInfo.InvariantCulture)} {unit}".Trim() : null;
}

using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;
using System.Globalization;

namespace Fargo.Cli.Commands.Items;

public sealed class ItemUsageCommand : Command
{
    public ItemUsageCommand(FargoApiClient client)
        : base("usage", """
            Show how much of its maximum mass a container item uses.

            The mass counts everything inside the container, including the
            containers nested in it. Items without a known mass count as zero,
            and the output says when there are any. The figure is kept up to
            date in the background; "Calculated at" is the age of the oldest
            stored figure behind it.

            Examples:
              fargo item usage 22222222-2222-2222-2222-222222222222
            """)
    {
        var guidArgument = new Argument<Guid>("guid")
        {
            Description = "The container item GUID."
        };

        Add(guidArgument);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var guid = parseResult.GetValue(guidArgument);

            var usage = await client.V1.Items[guid].Usage.GetAsync(cancellationToken: cancellationToken);

            if (usage is null)
            {
                Console.Error.WriteLine("Item not found.");
                return 1;
            }

            Write(usage);

            return 0;
        });
    }

    private static void Write(ItemContainerUsageDto usage)
    {
        new DetailWriter()
            .Title("Container usage")
            .Field("GUID", usage.ContainerGuid)
            .Field("Used mass", FormatMass(usage.Mass?.Used))
            .Field("Maximum mass", FormatMass(usage.Mass?.Maximum))
            .Field("Utilization", FormatPercentage(usage.Mass?.UtilizationPercentage))
            .Field("Contains items without mass", usage.ContainsItemsWithoutMass)
            .Field("Calculated at", usage.CalculatedAt?.ToString("u", CultureInfo.InvariantCulture))
            .Write();
    }

    internal static string? FormatMass(Mass? mass)
    {
        if (mass?.Value is not { } value)
        {
            return null;
        }

        return $"{value.ToString(CultureInfo.InvariantCulture)} {mass.Unit}".Trim();
    }

    internal static string? FormatPercentage(double? percentage)
        => percentage is { } value ? $"{value.ToString("0.##", CultureInfo.InvariantCulture)}%" : null;
}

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

            Lost mass and lost volume are the lost items, lost event-tracked stock and, for
            the mass, everything inside a lost container below this one. Lost stock takes no
            capacity, so it is not part of the used figures.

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
            .Field("Mass utilization", FormatPercentage(usage.Mass?.UtilizationPercentage))
            .Field("Lost mass", FormatMass(usage.Mass?.Lost))
            .Field("Contains items without mass", usage.ContainsItemsWithoutMass)
            .Field("Used volume", FormatMeasure(usage.Volume?.Used))
            .Field("Maximum volume", FormatMeasure(usage.Volume?.Maximum))
            .Field("Volume utilization", FormatPercentage(usage.Volume?.UtilizationPercentage))
            .Field("Lost volume", FormatMeasure(usage.Volume?.Lost))
            .Field("Contains items without volume", usage.ContainsItemsWithoutVolume)
            .Field("Calculated at", usage.CalculatedAt?.ToString("u", CultureInfo.InvariantCulture))
            .Write();
    }

    internal static string? FormatMass(Mass? mass)
        => FormatMeasure(mass?.Value, mass?.Unit);

    internal static string? FormatMeasure(Volume? volume)
        => FormatMeasure(volume?.Value, volume?.Unit);

    private static string? FormatMeasure(double? value, string? unit)
        => value is { } number ? $"{number.ToString(CultureInfo.InvariantCulture)} {unit}".Trim() : null;

    internal static string? FormatPercentage(double? percentage)
        => percentage is { } value ? $"{value.ToString("0.##", CultureInfo.InvariantCulture)}%" : null;
}

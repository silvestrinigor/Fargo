namespace Fargo.Core.Events;

/// <summary>
/// The rules that turn the utilization of a container into a <see cref="CapacityBand"/>.
/// </summary>
public static class CapacityBands
{
    /// <summary>
    /// How far, in percentage points, utilization must fall below the threshold of a band before the container leaves
    /// it. Reaching a higher band is reported at once. The margin stops a container that hovers around a threshold from
    /// reporting every time it crosses.
    /// </summary>
    public const double HysteresisPercentagePoints = 2;

    /// <summary>
    /// The band of a utilization, with no memory of the previous one: 50% is <see cref="CapacityBand.Half"/>, 80%
    /// <see cref="CapacityBand.High"/>, 90% <see cref="CapacityBand.Critical"/>, 100%
    /// <see cref="CapacityBand.Reached"/> and above 100% <see cref="CapacityBand.Exceeded"/>.
    /// </summary>
    public static CapacityBand Of(double utilizationPercentage) => utilizationPercentage switch
    {
        > 100 => CapacityBand.Exceeded,
        >= 100 => CapacityBand.Reached,
        >= 90 => CapacityBand.Critical,
        >= 80 => CapacityBand.High,
        >= 50 => CapacityBand.Half,
        _ => CapacityBand.None,
    };

    /// <summary>
    /// The band a container is in now, given the band it was last reported in. A higher band applies at once. A lower
    /// one applies only when utilization is <see cref="HysteresisPercentagePoints"/> below the threshold of the
    /// previous band, and then it is the band of the utilization.
    /// </summary>
    public static CapacityBand Next(CapacityBand previous, double utilizationPercentage)
    {
        var current = Of(utilizationPercentage);

        if (current >= previous)
        {
            return current;
        }

        return utilizationPercentage < Threshold(previous) - HysteresisPercentagePoints ? current : previous;
    }

    /// <summary>
    /// The utilization at which a band starts. <see cref="CapacityBand.Exceeded"/> starts just above 100.
    /// </summary>
    public static double Threshold(CapacityBand band) => band switch
    {
        CapacityBand.None => 0,
        CapacityBand.Half => 50,
        CapacityBand.High => 80,
        CapacityBand.Critical => 90,
        CapacityBand.Reached or CapacityBand.Exceeded => 100,
        _ => throw new ArgumentOutOfRangeException(nameof(band), band, "Unknown capacity band."),
    };
}

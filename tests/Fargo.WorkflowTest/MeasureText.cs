using System.Globalization;

namespace Fargo.WorkflowTest;

/// <summary>
/// Measurements are text such as <c>"2.5 kg"</c>; the scenarios compare the numbers, so this reads the number back.
/// </summary>
internal static class MeasureText
{
    public static double? Amount(string? measure)
    {
        if (string.IsNullOrWhiteSpace(measure))
        {
            return null;
        }

        var number = measure.Trim().Split(' ', 2)[0];

        return double.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}

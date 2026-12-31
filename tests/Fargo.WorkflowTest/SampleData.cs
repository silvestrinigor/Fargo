namespace Fargo.WorkflowTest;

/// <summary>
/// Builds valid, non-colliding sample values for the optional article detail the
/// scenarios populate: a colour from a fixed palette and a unique EAN-13 external
/// id. The palette is upper-case hex, the form the server returns, so colours
/// round-trip exactly.
/// </summary>
internal static class SampleData
{
    private static readonly string[] Palette =
        ["#1A2B3C", "#C0392B", "#27AE60", "#2980B9", "#8E44AD", "#F39C12"];

    public static string Color(int index) => Palette[Math.Abs(index) % Palette.Length];

    /// <summary>
    /// A valid EAN-13 derived from <paramref name="seed"/>. External ids are unique
    /// per article, so each caller passes a distinct seed.
    /// </summary>
    public static string Ean13(string seed)
    {
        // Derive 12 stable digits from the seed's hash.
        var h = (uint)seed.GetHashCode();
        var twelve = (200000000000UL + (h % 700000000000UL)).ToString("D12");

        // EAN-13 check digit: weights 1,3 alternating over the first 12 digits.
        var sum = 0;
        for (var i = 0; i < 12; i++)
        {
            var d = twelve[i] - '0';
            sum += (i % 2 == 0) ? d : d * 3;
        }
        var check = (10 - (sum % 10)) % 10;

        return twelve + check.ToString();
    }
}

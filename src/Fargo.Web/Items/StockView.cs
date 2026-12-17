namespace Fargo.Web.Items;

/// <summary>
/// What the Contents topic draws from the usage and inventory numbers: the fill of a bar, the capacity band, and the
/// order of the inventory lines.
/// </summary>
public static class StockView
{
    /// <summary>The most inventory lines shown before "show more".</summary>
    public const int InventoryLimit = 50;

    /// <summary>The <c>CapacityBand</c> numbers of the API contract.</summary>
    public const int BandNone = 0;

    public const int BandHalf = 1;

    public const int BandHigh = 2;

    public const int BandCritical = 3;

    public const int BandReached = 4;

    public const int BandExceeded = 5;

    /// <summary>
    /// The width of a meter, from 0 to 100. Over capacity it is full, so the bar never leaves its track.
    /// </summary>
    public static double Fill(double? percent)
        => percent is { } value && !double.IsNaN(value) ? Math.Clamp(value, 0, 100) : 0;

    public static bool IsOver(double? percent) => percent > 100;

    /// <summary>
    /// The band of a share of the maximum, with the thresholds of the API: 50, 80, 90, 100 and above 100 percent.
    /// Without a maximum there is no share, so the band is none.
    /// </summary>
    public static int Band(double? percent) => percent switch
    {
        null => BandNone,
        > 100 => BandExceeded,
        >= 100 => BandReached,
        >= 90 => BandCritical,
        >= 80 => BandHigh,
        >= 50 => BandHalf,
        _ => BandNone
    };

    /// <summary>
    /// Whether a measure the API wrote, such as "0 kg" or "2.5 kg", is nothing. A missing measure is nothing too.
    /// </summary>
    public static bool IsZero(string? measure)
    {
        if (string.IsNullOrWhiteSpace(measure))
        {
            return true;
        }

        var text = measure.AsSpan().TrimStart();
        var length = 0;

        while (length < text.Length && (char.IsAsciiDigit(text[length]) || text[length] is '.' or '-' or '+'))
        {
            length++;
        }

        return double.TryParse(text[..length], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value)
            && value == 0;
    }

    /// <summary>
    /// The width of an inventory bar, from 0 to 100, against the line with the most.
    /// </summary>
    public static double Share(double count, double largest)
        => largest <= 0 ? 0 : Math.Clamp(count / largest * 100, 0, 100);

    /// <summary>
    /// The lines with the most first. Lines with the same count go by article name, then by identifier so the order
    /// does not change between loads.
    /// </summary>
    public static IReadOnlyList<ContainerInventoryLine> Order(
        IEnumerable<ContainerInventoryLine> lines, Func<Guid, string?> articleName)
        => [.. lines
            .OrderByDescending(l => l.Count)
            .ThenBy(l => articleName(l.ArticleGuid) ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(l => l.ArticleGuid)];
}

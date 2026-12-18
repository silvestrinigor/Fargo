using Fargo.Web.Resources;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Fargo.Web.Articles;

public enum MeasureKind
{
    Mass,
    Length,
    Volume
}

/// <summary>
/// The measure formats the API accepts: a number, an optional space and a unit in any case, for example "2.5 kg".
/// </summary>
public static partial class Measures
{
    public const string MassUnits = "mg, g, kg, t, oz, lb";

    public const string LengthUnits = "mm, cm, m, in, ft";

    public const string VolumeUnits = "mm3, cm3, m3, in3, ft3";

    [GeneratedRegex(@"^\d+(\.\d+)?\s?(mg|g|kg|t|oz|lb)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MassPattern();

    [GeneratedRegex(@"^\d+(\.\d+)?\s?(mm|cm|m|in|ft)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LengthPattern();

    [GeneratedRegex(@"^\d+(\.\d+)?\s?(mm3|cm3|m3|in3|ft3)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VolumePattern();

    public static bool IsValid(MeasureKind kind, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var text = value.Trim();

        return kind switch
        {
            MeasureKind.Mass => MassPattern().IsMatch(text),
            MeasureKind.Volume => VolumePattern().IsMatch(text),
            _ => LengthPattern().IsMatch(text)
        };
    }

    /// <summary>
    /// Reads a shelf life written as the API's <c>TimeSpan</c> (<c>d.hh:mm:ss</c>) as whole days.
    /// </summary>
    public static int? ShelfLifeDays(string? shelfLife)
        => TimeSpan.TryParse(shelfLife, CultureInfo.InvariantCulture, out var span)
            ? (int)Math.Round(span.TotalDays)
            : null;

    /// <summary>
    /// Writes whole days as the API's <c>TimeSpan</c> format, for example 730 as "730.00:00:00".
    /// </summary>
    public static string ShelfLifeText(int days)
        => TimeSpan.FromDays(days).ToString("c", CultureInfo.InvariantCulture);
}

/// <summary>
/// Validates a mass or length text field against <see cref="Measures"/>. An empty value is valid.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class MeasureAttribute(MeasureKind kind) : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (Measures.IsValid(kind, value as string))
        {
            return ValidationResult.Success;
        }

        var (example, units) = kind switch
        {
            MeasureKind.Mass => ("2.5 kg", Measures.MassUnits),
            MeasureKind.Volume => ("1.5 m3", Measures.VolumeUnits),
            _ => ("10 cm", Measures.LengthUnits)
        };

        return new ValidationResult(
            ValidationText.Format(nameof(ValidationText.MeasureInvalid), example, units),
            validationContext.MemberName is { } member ? [member] : null);
    }
}

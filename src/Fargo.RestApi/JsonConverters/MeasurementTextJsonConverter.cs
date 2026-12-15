using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Fargo.RestApi.JsonConverters;

/// <summary>
/// A measurement is text: a number and a unit, such as <c>"2.5 kg"</c>. The unit is parsed by
/// <paramref name="parseUnit"/> (which returns <see langword="null"/> for anything not accepted) and written in the
/// spelling given by <paramref name="abbreviationOf"/>; the number is kept as given, with no conversion.
/// </summary>
/// <remarks>
/// <para>
/// Input accepts an optional sign, a decimal point, an optional exponent (<c>1e3</c>), any whitespace, or none, between
/// the number and the unit, and the unit in any case. It rejects a missing number or unit, a decimal comma, a thousands
/// separator, <c>NaN</c> and <c>Infinity</c>.
/// </para>
/// <para>
/// Output is the shortest invariant-culture text of the number that round-trips the double, a space, and the unit. A
/// number below 0.0001 or from 1e17 up is written with an exponent (<c>1E-05</c>, <c>1E17</c>), without a
/// plus sign, which the JSON writer would escape.
/// </para>
/// </remarks>
public sealed partial class MeasurementTextJsonConverter<TQuantity, TUnit>(
    string label,
    string example,
    string acceptedUnits,
    Func<string, TUnit?> parseUnit,
    Func<double, TUnit, TQuantity> create,
    Func<TQuantity, double> valueOf,
    Func<TQuantity, TUnit> unitOf,
    Func<TUnit, string> abbreviationOf) : JsonConverter<TQuantity>
    where TQuantity : struct
    where TUnit : struct, Enum
{
    [GeneratedRegex(@"^\s*(?<number>[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?)\s*(?<unit>[A-Za-z][A-Za-z0-9]*)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex MeasurementPattern();

    public override TQuantity Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException(Expected());
        }

        var match = MeasurementPattern().Match(reader.GetString()!);

        if (!match.Success
            || !double.TryParse(
                match.Groups["number"].Value,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var number)
            || !double.IsFinite(number))
        {
            throw new JsonException(Expected());
        }

        var unitText = match.Groups["unit"].Value;

        var unit = parseUnit(unitText)
            ?? throw new JsonException($"{label} unit '{unitText}' is not valid. Use one of: {acceptedUnits}.");

        return create(number, unit);
    }

    public override void Write(Utf8JsonWriter writer, TQuantity value, JsonSerializerOptions options)
        => writer.WriteStringValue(Format(valueOf(value), abbreviationOf(unitOf(value))));

    private string Expected()
        => $"{label} must be text with a number and a unit, such as '{example}'. Use one of: {acceptedUnits}.";

    private static string Format(double value, string unit)
        => string.Create(CultureInfo.InvariantCulture, $"{value:R} {unit}").Replace("E+", "E");
}

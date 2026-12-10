using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fargo.RestApi.JsonConverters;

/// <summary>
/// A measurement is <c>{ "value": 2.5, "unit": "kg" }</c>. The unit is parsed by <paramref name="parseUnit"/> (which returns
/// <see langword="null"/> for anything not accepted) and written in the spelling given by <paramref name="abbreviationOf"/>.
/// The value is kept as given, with no conversion. Unknown properties are ignored; duplicate or missing
/// <c>value</c>/<c>unit</c> are rejected.
/// </summary>
public sealed class MeasurementJsonConverter<TQuantity, TUnit>(
    string label,
    string acceptedUnits,
    Func<string, TUnit?> parseUnit,
    Func<double, TUnit, TQuantity> create,
    Func<TQuantity, double> valueOf,
    Func<TQuantity, TUnit> unitOf,
    Func<TUnit, string> abbreviationOf) : JsonConverter<TQuantity>
    where TQuantity : struct
    where TUnit : struct, Enum
{
    public override TQuantity Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException($"{label} must be an object with 'value' (number) and 'unit' (string) fields.");
        }

        double? value = null;
        TUnit? unit = null;

        while (true)
        {
            if (!reader.Read())
            {
                throw new JsonException($"Unexpected end of JSON while reading {label}.");
            }

            if (reader.TokenType == JsonTokenType.EndObject)
            {
                break;
            }

            // After StartObject the reader only yields PropertyName or EndObject, so no other token needs handling.
            if (IsIgnoreCase(ref reader, "value"))
            {
                reader.Read();

                if (value is not null)
                {
                    throw new JsonException($"{label} 'value' is repeated.");
                }

                if (reader.TokenType != JsonTokenType.Number
                    || !reader.TryGetDouble(out var number)
                    || !double.IsFinite(number))
                {
                    throw new JsonException($"{label} 'value' must be a number.");
                }

                value = number;
            }
            else if (IsIgnoreCase(ref reader, "unit"))
            {
                reader.Read();

                if (unit is not null)
                {
                    throw new JsonException($"{label} 'unit' is repeated.");
                }

                var parsed = reader.TokenType == JsonTokenType.String ? parseUnit(reader.GetString()!) : null;

                unit = parsed ?? throw new JsonException($"{label} 'unit' must be one of: {acceptedUnits}.");
            }
            else
            {
                reader.Read();
                reader.Skip();
            }
        }

        if (value is null || unit is null)
        {
            throw new JsonException($"{label} needs both 'value' and 'unit'.");
        }

        return create(value.Value, unit.Value);
    }

    public override void Write(Utf8JsonWriter writer, TQuantity value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber("value", valueOf(value));
        writer.WriteString("unit", abbreviationOf(unitOf(value)));
        writer.WriteEndObject();
    }

    private static bool IsIgnoreCase(ref Utf8JsonReader reader, string name)
        => string.Equals(reader.GetString(), name, StringComparison.OrdinalIgnoreCase);
}

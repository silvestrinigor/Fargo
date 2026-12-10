using Fargo.Core.Units;
using System.Text.Json;
using System.Text.Json.Serialization;
using UnitsNet;

namespace Fargo.RestApi.JsonConverters;

/// <summary>
/// A Length is <c>{ "value": 2.5, "unit": "cm" }</c>. The unit is an abbreviation from
/// <see cref="MeasurementUnits.Length"/>, accepted in any case and always written in its canonical spelling; numbers,
/// other abbreviations and other UnitsNet units are rejected. The value is kept as given, with no conversion.
/// </summary>
public sealed class LengthJsonConverter : JsonConverter<Length>
{
    public override Length Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Length must be an object with 'value' (number) and 'unit' (string) fields.");
        }

        double? value = null;
        LengthUnitDefinition? unit = null;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                break;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected a property name inside the length object.");
            }

            var propertyName = reader.GetString()!;
            reader.Read();

            switch (propertyName.ToLowerInvariant())
            {
                case "value":
                    if (reader.TokenType != JsonTokenType.Number)
                    {
                        throw new JsonException("Length 'value' must be a number.");
                    }

                    value = reader.GetDouble();
                    break;

                case "unit":
                    if (reader.TokenType != JsonTokenType.String
                        || !MeasurementUnits.TryParseLength(reader.GetString(), out var parsed))
                    {
                        throw new JsonException(
                            $"Length 'unit' must be one of: {MeasurementUnits.LengthAbbreviations}.");
                    }

                    unit = parsed;
                    break;

                default:
                    reader.Skip();
                    break;
            }
        }

        if (value is null || unit is null)
        {
            throw new JsonException("Length needs both 'value' and 'unit'.");
        }

        return Length.From(value.Value, unit.UnitsNetUnit);
    }

    public override void Write(Utf8JsonWriter writer, Length value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();

        writer.WriteNumber("value", value.Value);

        writer.WriteString("unit", MeasurementUnits.Of(value.Unit).Abbreviation);

        writer.WriteEndObject();
    }
}

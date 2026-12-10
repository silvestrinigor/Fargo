using Fargo.Core.Units;
using System.Text.Json;
using System.Text.Json.Serialization;
using UnitsNet;

namespace Fargo.RestApi.JsonConverters;

/// <summary>
/// An Volume is <c>{ "value": 2.5, "unit": "m3" }</c>. The unit is an abbreviation from
/// <see cref="MeasurementUnits.Volume"/>, accepted in any case and always written in its canonical spelling; numbers,
/// other abbreviations and other UnitsNet units are rejected. The value is kept as given, with no conversion.
/// </summary>
public sealed class VolumeJsonConverter : JsonConverter<Volume>
{
    public override Volume Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Volume must be an object with 'value' (number) and 'unit' (string) fields.");
        }

        double? value = null;
        VolumeUnitDefinition? unit = null;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                break;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected a property name inside the volume object.");
            }

            var propertyName = reader.GetString()!;
            reader.Read();

            switch (propertyName.ToLowerInvariant())
            {
                case "value":
                    if (reader.TokenType != JsonTokenType.Number)
                    {
                        throw new JsonException("Volume 'value' must be a number.");
                    }

                    value = reader.GetDouble();
                    break;

                case "unit":
                    if (reader.TokenType != JsonTokenType.String
                        || !MeasurementUnits.TryParseVolume(reader.GetString(), out var parsed))
                    {
                        throw new JsonException(
                            $"Volume 'unit' must be one of: {MeasurementUnits.VolumeAbbreviations}.");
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
            throw new JsonException("Volume needs both 'value' and 'unit'.");
        }

        return Volume.From(value.Value, unit.UnitsNetUnit);
    }

    public override void Write(Utf8JsonWriter writer, Volume value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();

        writer.WriteNumber("value", value.Value);

        writer.WriteString("unit", MeasurementUnits.Of(value.Unit).Abbreviation);

        writer.WriteEndObject();
    }
}

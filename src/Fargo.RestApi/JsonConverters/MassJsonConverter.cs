using Fargo.Core.Units;
using System.Text.Json;
using System.Text.Json.Serialization;
using UnitsNet;

namespace Fargo.RestApi.JsonConverters;

/// <summary>
/// A Mass is <c>{ "value": 2.5, "unit": "kg" }</c>. The unit is an abbreviation from
/// <see cref="MeasurementUnits.Mass"/>, accepted in any case and always written in its canonical spelling; numbers,
/// other abbreviations and other UnitsNet units are rejected. The value is kept as given, with no conversion.
/// </summary>
public sealed class MassJsonConverter : JsonConverter<Mass>
{
    public override Mass Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Mass must be an object with 'value' (number) and 'unit' (string) fields.");
        }

        double? value = null;
        MassUnitDefinition? unit = null;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                break;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected a property name inside the mass object.");
            }

            var propertyName = reader.GetString()!;
            reader.Read();

            switch (propertyName.ToLowerInvariant())
            {
                case "value":
                    if (reader.TokenType != JsonTokenType.Number)
                    {
                        throw new JsonException("Mass 'value' must be a number.");
                    }

                    value = reader.GetDouble();
                    break;

                case "unit":
                    if (reader.TokenType != JsonTokenType.String
                        || !MeasurementUnits.TryParseMass(reader.GetString(), out var parsed))
                    {
                        throw new JsonException(
                            $"Mass 'unit' must be one of: {MeasurementUnits.MassAbbreviations}.");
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
            throw new JsonException("Mass needs both 'value' and 'unit'.");
        }

        return Mass.From(value.Value, unit.UnitsNetUnit);
    }

    public override void Write(Utf8JsonWriter writer, Mass value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();

        writer.WriteNumber("value", value.Value);

        writer.WriteString("unit", MeasurementUnits.Of(value.Unit).Abbreviation);

        writer.WriteEndObject();
    }
}

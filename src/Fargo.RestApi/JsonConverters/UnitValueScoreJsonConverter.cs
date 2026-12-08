using Fargo.Core.Informations;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fargo.RestApi.JsonConverters;

public sealed class UnitValueScoreJsonConverter : JsonConverter<UnitValueScore>
{
    public override UnitValueScore Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out var value))
        {
            throw new JsonException("UnitValueScore must be an integer.");
        }

        try
        {
            return new UnitValueScore(value);
        }
        catch (ArgumentException ex)
        {
            throw new JsonException("Invalid UnitValueScore format.", ex);
        }
    }

    public override void Write(Utf8JsonWriter writer, UnitValueScore value, JsonSerializerOptions options)
    {
        writer.WriteNumberValue(value.Value);
    }
}

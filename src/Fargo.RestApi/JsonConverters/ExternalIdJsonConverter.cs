using Fargo.Core.Informations;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fargo.RestApi.JsonConverters;

public sealed class ExternalIdJsonConverter : JsonConverter<ExternalId>
{
    public override ExternalId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("ExternalId must be a string.");
        }

        var value = reader.GetString()!;

        try
        {
            return new ExternalId(value);
        }
        catch (ArgumentException ex)
        {
            throw new JsonException("Invalid ExternalId format.", ex);
        }
    }

    public override void Write(Utf8JsonWriter writer, ExternalId value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.Value);
    }
}

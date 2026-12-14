using Fargo.Application.Auditing;
using Fargo.Core.Audits;
using System.Text;
using System.Text.Json;

namespace Fargo.Infrastructure.Json;

internal static class AuditMetadataJson
{
    public static string Serialize(AuditMetadata metadata)
    {
        using var stream = new MemoryStream();

        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();

            foreach (var (name, value) in metadata.Values)
            {
                writer.WritePropertyName(name);
                AuditValueJson.Write(writer, value);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    public static AuditMetadata Deserialize(string json)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));

        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Audit metadata JSON must contain an object.");
        }

        var root = (AuditValue.Object)AuditValueJson.Read(ref reader);

        var metadata = new AuditMetadata();

        foreach (var (name, value) in root.Value)
        {
            metadata.Add(name, value);
        }

        return metadata;
    }
}

using Fargo.Application.Auditing;
using Fargo.Core.Audits;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fargo.RestApi.JsonConverters;

public sealed class AuditValueJsonConverter : JsonConverter<AuditValue>
{
    public override AuditValue Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => AuditValueJson.Read(ref reader);

    public override void Write(Utf8JsonWriter writer, AuditValue value, JsonSerializerOptions options)
        => AuditValueJson.Write(writer, value);
}

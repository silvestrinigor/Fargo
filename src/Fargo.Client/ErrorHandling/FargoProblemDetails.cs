using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fargo.Client.ErrorHandling;

/// <summary>
/// A minimal RFC 7807 problem details representation matching the shape the
/// Fargo server returns for error responses. Extension members (such as
/// <c>traceId</c>, <c>errorType</c>, <c>actorType</c> or <c>actionType</c>) are
/// captured in <see cref="Extensions"/>.
/// </summary>
public sealed class FargoProblemDetails
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("status")]
    public int? Status { get; set; }

    [JsonPropertyName("detail")]
    public string? Detail { get; set; }

    [JsonPropertyName("instance")]
    public string? Instance { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }

    /// <summary>
    /// Reads an extension value as text: strings as is, other values as their raw JSON. Returns
    /// <c>null</c> when it is absent or JSON <c>null</c>.
    /// </summary>
    public string? GetExtensionString(string name)
    {
        if (Extensions is null || !Extensions.TryGetValue(name, out var element))
        {
            return null;
        }

        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Null => null,
            _ => element.GetRawText()
        };
    }

    /// <summary>
    /// The stable code to word the error by (the <c>errorCode</c> extension), or <see langword="null"/> when the
    /// response has none. Codes are listed by <c>GET /v1/metadata/error-codes</c>.
    /// </summary>
    [JsonIgnore]
    public string? ErrorCode => GetExtensionString("errorCode");

    /// <summary>
    /// The values the error reports with its code (the <c>parameters</c> extension), as text. Empty when there are
    /// none.
    /// </summary>
    public IReadOnlyDictionary<string, string?> GetParameters()
        => Extensions is not null && Extensions.TryGetValue("parameters", out var parameters)
            ? ReadParameters(parameters)
            : new Dictionary<string, string?>();

    /// <summary>
    /// For an invalid request body, the invalid fields with their codes (the <c>errorDetails</c> extension). Empty
    /// when there are none.
    /// </summary>
    public IReadOnlyList<FargoErrorDetail> GetErrorDetails()
    {
        if (Extensions is null
            || !Extensions.TryGetValue("errorDetails", out var details)
            || details.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var result = new List<FargoErrorDetail>();

        foreach (var detail in details.EnumerateArray())
        {
            if (detail.ValueKind != JsonValueKind.Object
                || !detail.TryGetProperty("field", out var field) || field.ValueKind != JsonValueKind.String
                || !detail.TryGetProperty("code", out var code) || code.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            result.Add(new FargoErrorDetail(
                field.GetString()!,
                code.GetString()!,
                detail.TryGetProperty("parameters", out var parameters)
                    ? ReadParameters(parameters)
                    : new Dictionary<string, string?>()));
        }

        return result;
    }

    private static IReadOnlyDictionary<string, string?> ReadParameters(JsonElement parameters)
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        if (parameters.ValueKind != JsonValueKind.Object)
        {
            return result;
        }

        foreach (var parameter in parameters.EnumerateObject())
        {
            result[parameter.Name] = parameter.Value.ValueKind switch
            {
                JsonValueKind.String => parameter.Value.GetString(),
                JsonValueKind.Null => null,
                _ => parameter.Value.GetRawText()
            };
        }

        return result;
    }

    /// <summary>
    /// Reads the ASP.NET validation <c>errors</c> extension (a map of field name
    /// to an array of error messages) produced for HTTP 400 responses. Returns
    /// an empty collection when no validation errors are present.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> GetValidationErrors()
    {
        var result = new Dictionary<string, IReadOnlyList<string>>(
            StringComparer.OrdinalIgnoreCase);

        if (Extensions is null
            || !Extensions.TryGetValue("errors", out var errors)
            || errors.ValueKind != JsonValueKind.Object)
        {
            return result;
        }

        foreach (var field in errors.EnumerateObject())
        {
            var messages = new List<string>();

            switch (field.Value.ValueKind)
            {
                case JsonValueKind.Array:
                    foreach (var item in field.Value.EnumerateArray())
                    {
                        var text = item.ValueKind == JsonValueKind.String
                            ? item.GetString()
                            : item.GetRawText();

                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            messages.Add(text!);
                        }
                    }

                    break;

                case JsonValueKind.String:
                    var single = field.Value.GetString();
                    if (!string.IsNullOrWhiteSpace(single))
                    {
                        messages.Add(single!);
                    }

                    break;
            }

            if (messages.Count > 0)
            {
                result[field.Name] = messages;
            }
        }

        return result;
    }
}

/// <summary>
/// One invalid field of a request body, with the code to word it by and the values the code reports.
/// </summary>
/// <param name="Field">The field as a path below the body, such as <c>dimension.lengthX</c>.</param>
public sealed record FargoErrorDetail(string Field, string Code, IReadOnlyDictionary<string, string?> Parameters);

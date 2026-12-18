using System.Text.Json;

namespace Fargo.RestApi.JsonConverters;

/// <summary>
/// A value in a request body that a converter rejects, with the error code a client words it by. An error that reports
/// values has its own subclass, and the bad-request handler turns its properties into the parameters of the response.
/// </summary>
/// <remarks>
/// It is a <see cref="JsonException"/>, so the serializer adds the path of the field (<c>$.mass</c>), which the
/// bad-request handler reports as the field of the error.
/// </remarks>
public class FargoValueJsonException(string code, string message, Exception? innerException = null)
    : JsonException(message, innerException)
{
    public string Code { get; } = code;
}

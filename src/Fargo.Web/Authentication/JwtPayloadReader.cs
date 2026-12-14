using System.Security.Claims;
using System.Text.Json;

namespace Fargo.Web.Authentication;

/// <summary>
/// Reads the claims from a Fargo access token (a JWT) so the web app can build
/// the cookie principal.
/// </summary>
/// <remarks>
/// The token is not re-validated here: it was just issued to this server by the
/// Fargo API over a trusted service-to-service call, and the API validates it on
/// every subsequent request. This reads the payload only to populate the cookie
/// with the user's identity for display and authorization in the UI.
/// </remarks>
public static class JwtPayloadReader
{
    public static IReadOnlyList<Claim> ReadClaims(string accessToken)
    {
        var parts = accessToken.Split('.');

        if (parts.Length < 2)
        {
            return [];
        }

        var json = Base64UrlDecode(parts[1]);

        using var document = JsonDocument.Parse(json);

        var claims = new List<Claim>();

        foreach (var property in document.RootElement.EnumerateObject())
        {
            switch (property.Value.ValueKind)
            {
                case JsonValueKind.Array:
                    foreach (var item in property.Value.EnumerateArray())
                    {
                        claims.Add(new Claim(property.Name, ValueToString(item)));
                    }

                    break;

                case JsonValueKind.Null:
                    break;

                default:
                    claims.Add(new Claim(property.Name, ValueToString(property.Value)));
                    break;
            }
        }

        return claims;
    }

    private static string ValueToString(JsonElement element)
        => element.ValueKind == JsonValueKind.String ? element.GetString()! : element.GetRawText();

    private static byte[] Base64UrlDecode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');

        padded = (padded.Length % 4) switch
        {
            2 => padded + "==",
            3 => padded + "=",
            _ => padded
        };

        return Convert.FromBase64String(padded);
    }
}

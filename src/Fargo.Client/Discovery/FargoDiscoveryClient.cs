using Fargo.Realtime.Contracts;
using System.Net.Http.Json;
using System.Text.Json;

namespace Fargo.Client.Discovery;

/// <summary>
/// Reads the public discovery document of a server, so a caller given only the API address finds the other services.
/// </summary>
/// <remarks>
/// Hand-written, not generated: the document sits outside the versioned routes and a client reads it before it knows
/// anything else about the server. The messaging document is behind authentication and is read with the generated
/// client (<c>V1.Discovery</c>).
/// </remarks>
public sealed class FargoDiscoveryClient(HttpClient httpClient)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Gets the public discovery document of the server at <paramref name="apiBaseAddress"/>.
    /// </summary>
    /// <exception cref="FargoDiscoveryNotSupportedException">
    /// The server answered, but not with a discovery document, as an older server does.
    /// </exception>
    /// <exception cref="HttpRequestException">The server could not be reached.</exception>
    public async Task<FargoDiscoveryDocument> GetAsync(Uri apiBaseAddress, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(apiBaseAddress);

        // An absolute path ignores any path base of the address, so build it from the authority and the base path.
        var baseWithSlash = apiBaseAddress.AbsoluteUri.EndsWith('/') ? apiBaseAddress : new Uri(apiBaseAddress.AbsoluteUri + "/");
        var address = new Uri(baseWithSlash, FargoDiscovery.Path.TrimStart('/'));

        using var response = await httpClient.GetAsync(address, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new FargoDiscoveryNotSupportedException(
                address, $"The server answered {(int)response.StatusCode} at {address}.");
        }

        try
        {
            var document = await response.Content.ReadFromJsonAsync<FargoDiscoveryDocument>(JsonOptions, cancellationToken);

            return document?.Services?.Api is not null
                ? document
                : throw new FargoDiscoveryNotSupportedException(address, $"The answer from {address} is not a discovery document.");
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new FargoDiscoveryNotSupportedException(
                address, $"The answer from {address} is not a discovery document.", exception);
        }
    }
}

/// <summary>
/// The server does not serve a discovery document, as is the case for a server older than this feature.
/// </summary>
public sealed class FargoDiscoveryNotSupportedException(Uri address, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public Uri Address { get; } = address;
}

namespace Fargo.Api.Discovery;

/// <summary>
/// The public addresses the API advertises in the discovery document. Configured in the <c>Discovery</c> section.
/// </summary>
public sealed class DiscoveryOptions
{
    public const string SectionName = "Discovery";

    public ApiDiscoveryOptions Api { get; init; } = new();

    public RealtimeDiscoveryOptions Realtime { get; init; } = new();

    internal static bool IsHttpUrl(Uri? url)
        => url is null || (url.IsAbsoluteUri && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps));
}

public sealed class ApiDiscoveryOptions
{
    /// <summary>
    /// The public base URL of the API. When empty, it is the address the request came to, which the forwarded headers
    /// correct behind a proxy.
    /// </summary>
    public Uri? Url { get; init; }
}

public sealed class RealtimeDiscoveryOptions
{
    /// <summary>
    /// The public base URL of the real-time service. When empty, the deployment has no real-time service.
    /// </summary>
    public Uri? Url { get; init; }

    /// <summary>
    /// The address the API probes to report the status. Defaults to <see cref="Url"/> with <c>/health</c>. Set it
    /// when the public address is not reachable from the API's network.
    /// </summary>
    public Uri? HealthUrl { get; init; }

    internal Uri? EffectiveHealthUrl
        => HealthUrl ?? (Url is null ? null : new Uri(Url.AbsoluteUri.TrimEnd('/') + "/health"));
}

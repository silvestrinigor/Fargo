namespace Fargo.Realtime.Contracts;

/// <summary>
/// The public document the API serves at <see cref="FargoDiscovery.Path"/>, so a client given only the API address
/// finds the other services.
/// </summary>
public sealed record FargoDiscoveryDocument(FargoDiscoveryServices Services);

/// <summary>
/// The services of a deployment. <see cref="Realtime"/> is <see langword="null"/> when the deployment has no
/// real-time service.
/// </summary>
public sealed record FargoDiscoveryServices(FargoDiscoveredService Api, FargoDiscoveredRealtimeService? Realtime);

public sealed record FargoDiscoveredService(Uri Url);

/// <summary>
/// The real-time service. <see cref="Url"/> is its base address, to which <see cref="HubPath"/> is appended.
/// <see cref="Status"/> is one of <see cref="FargoDiscovery.Statuses"/>, as last seen by the API: it can be up to
/// half a minute old.
/// </summary>
public sealed record FargoDiscoveredRealtimeService(Uri Url, string HubPath, string Status);

/// <summary>
/// Where the discovery document lives and the values of its fields.
/// </summary>
public static class FargoDiscovery
{
    /// <summary>
    /// Relative to the API base address, outside the versioned routes, and readable without a token.
    /// </summary>
    public const string Path = "/.well-known/fargo";

    public static class Statuses
    {
        public const string Up = "up";

        public const string Down = "down";

        /// <summary>
        /// The API has not checked the service yet.
        /// </summary>
        public const string Unknown = "unknown";
    }
}

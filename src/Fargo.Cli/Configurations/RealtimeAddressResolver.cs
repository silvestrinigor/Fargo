namespace Fargo.Cli.Configurations;

public enum RealtimeAddressSource
{
    Option,
    Config,
}

/// <summary>
/// Either the real-time address and where it came from, or <see cref="Error"/> saying why there is none.
/// </summary>
public sealed record RealtimeAddressResult(
    Uri? Url,
    RealtimeAddressSource? Source,
    string? Error = null);

/// <summary>
/// Finds the real-time service address: the <c>--realtime-server</c> option, then the configured address.
/// </summary>
public static class RealtimeAddressResolver
{
    public static RealtimeAddressResult Resolve(Uri? optionValue, Uri? configuredValue)
    {
        if (optionValue is not null)
        {
            return new RealtimeAddressResult(optionValue, RealtimeAddressSource.Option);
        }

        if (configuredValue is not null)
        {
            return new RealtimeAddressResult(configuredValue, RealtimeAddressSource.Config);
        }

        return new RealtimeAddressResult(
            null,
            null,
            "No real-time server is configured. Pass --realtime-server <url> or run "
            + "'fargo config set-realtime-server --url <url>'.");
    }
}

using Fargo.Client.Discovery;
using Fargo.Realtime.Contracts;

namespace Fargo.Cli.Configurations;

public enum RealtimeAddressSource
{
    Option,
    Config,
    Discovery,
}

/// <summary>
/// Either the real-time address and where it came from, or <see cref="Error"/> saying why there is none.
/// <see cref="Status"/> is the status discovery reported, when the address came from discovery.
/// </summary>
public sealed record RealtimeAddressResult(
    Uri? Url,
    RealtimeAddressSource? Source,
    string? Status = null,
    string? Error = null);

/// <summary>
/// Finds the real-time service address: the <c>--realtime-server</c> option, then the configured address, then
/// discovery from the active server.
/// </summary>
public sealed class RealtimeAddressResolver(FargoDiscoveryClient discoveryClient)
{
    public async Task<RealtimeAddressResult> ResolveAsync(
        Uri? optionValue,
        Uri? configuredValue,
        Uri? activeServer,
        CancellationToken cancellationToken)
    {
        if (optionValue is not null)
        {
            return new RealtimeAddressResult(optionValue, RealtimeAddressSource.Option);
        }

        if (configuredValue is not null)
        {
            return new RealtimeAddressResult(configuredValue, RealtimeAddressSource.Config);
        }

        if (activeServer is null)
        {
            return Failed("No server is configured. Set one with 'fargo config set-server --url <url>'.");
        }

        FargoDiscoveryDocument document;

        try
        {
            document = await discoveryClient.GetAsync(activeServer, cancellationToken);
        }
        catch (FargoDiscoveryNotSupportedException)
        {
            return Failed(
                $"The server at {activeServer} does not support discovery, so the real-time address is unknown. "
                + "Pass --realtime-server <url> or run 'fargo config set-realtime-server --url <url>'.");
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException
                                              && !cancellationToken.IsCancellationRequested)
        {
            return Failed(
                $"Could not reach the server at {activeServer} to find the real-time service: {exception.Message} "
                + "Pass --realtime-server <url> to skip discovery.");
        }

        return document.Services.Realtime is { } realtime
            ? new RealtimeAddressResult(realtime.Url, RealtimeAddressSource.Discovery, realtime.Status)
            : Failed($"The server at {activeServer} has no real-time service.");
    }

    private static RealtimeAddressResult Failed(string message) => new(null, null, Error: message);
}

using Fargo.Realtime.Contracts;
using Microsoft.Extensions.Options;

namespace Fargo.Api.Discovery;

/// <summary>
/// The status of the real-time service, as last seen on its health endpoint.
/// </summary>
/// <remarks>
/// A request never waits for the probe: <see cref="GetStatus"/> returns the last result and, when it is older than
/// <see cref="Interval"/>, starts one probe in the background. So the status can be up to one interval old, and is
/// <see cref="FargoDiscovery.Statuses.Unknown"/> until the first probe ends.
/// </remarks>
public sealed partial class RealtimeStatusProbe(
    IHttpClientFactory httpClientFactory,
    IOptions<DiscoveryOptions> options,
    TimeProvider timeProvider,
    ILogger<RealtimeStatusProbe> logger)
{
    public const string HttpClientName = "fargo-realtime-health";

    internal static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    private readonly Lock gate = new();

    private string status = FargoDiscovery.Statuses.Unknown;

    private DateTimeOffset? checkedAt;

    private Task? refresh;

    public string GetStatus()
    {
        lock (gate)
        {
            if (refresh is null && (checkedAt is null || timeProvider.GetUtcNow() - checkedAt >= Interval))
            {
                refresh = RefreshAsync();
            }

            return status;
        }
    }

    internal Task WaitForRefreshAsync()
    {
        lock (gate)
        {
            return refresh ?? Task.CompletedTask;
        }
    }

    private async Task RefreshAsync()
    {
        // Leave the lock before probing.
        await Task.Yield();

        var result = await ProbeAsync();

        lock (gate)
        {
            status = result;
            checkedAt = timeProvider.GetUtcNow();
            refresh = null;
        }
    }

    private async Task<string> ProbeAsync()
    {
        var healthUrl = options.Value.Realtime.EffectiveHealthUrl;

        if (healthUrl is null)
        {
            return FargoDiscovery.Statuses.Unknown;
        }

        using var timeout = new CancellationTokenSource(Timeout, timeProvider);

        try
        {
            using var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.GetAsync(healthUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

            return response.IsSuccessStatusCode ? FargoDiscovery.Statuses.Up : FargoDiscovery.Statuses.Down;
        }
        catch (Exception exception)
        {
            // Any failure, a timeout included, means clients cannot count on the service.
            LogProbeFailed(logger, exception, healthUrl);

            return FargoDiscovery.Statuses.Down;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The real-time service health check at {HealthUrl} failed.")]
    private static partial void LogProbeFailed(ILogger logger, Exception exception, Uri healthUrl);
}

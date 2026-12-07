using Fargo.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Fargo.Api.Discovery;

public static class DiscoveryServiceCollectionExtensions
{
    public static IServiceCollection AddFargoDiscovery(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<DiscoveryOptions>()
            .Bind(configuration.GetSection(DiscoveryOptions.SectionName))
            .Validate(
                options => DiscoveryOptions.IsHttpUrl(options.Api.Url)
                    && DiscoveryOptions.IsHttpUrl(options.Realtime.Url)
                    && DiscoveryOptions.IsHttpUrl(options.Realtime.HealthUrl),
                "Discovery:Api:Url, Discovery:Realtime:Url and Discovery:Realtime:HealthUrl must be absolute http or https URLs.")
            .ValidateOnStart();

        // The API publishes nothing to the inbox: it reads these options only to report the names, so it must be given
        // the same Inbox section as the inbox worker.
        services
            .AddOptions<InboxOptions>()
            .Bind(configuration.GetSection(InboxOptions.SectionName));

        services.TryAddSingleton(TimeProvider.System);

        services.AddHttpClient(RealtimeStatusProbe.HttpClientName);

        services.AddSingleton<RealtimeStatusProbe>();

        return services;
    }
}

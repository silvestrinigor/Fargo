using Fargo.Application.IntegrationEvents;
using Fargo.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Fargo.Infrastructure.DependencyInjection;

public static class MessagingServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Requires an <see cref="IConnection"/> registration, for example from the Aspire RabbitMQ client
        /// integration (added by the host that publishes).
        /// </summary>
        internal IServiceCollection AddFargoMessaging(IConfiguration configuration)
        {
            services
            .AddOptions<RabbitMqEventOptions>()
            .Bind(configuration.GetSection(RabbitMqEventOptions.SectionName))
            .ValidateDataAnnotations();

            // The connection is resolved lazily, on the first publish, so the
            // host starts even while the broker is down.
            services.AddSingleton<IEventPublisher>(sp => new RabbitMqEventPublisher(
                () => sp.GetRequiredService<IConnection>(),
                sp.GetRequiredService<IOptions<RabbitMqEventOptions>>()));

            return services;
        }

        /// <summary>
        /// Registers <see cref="RabbitMqIntegrationEventConsumer"/> as a hosted service that subscribes to every
        /// integration event. Opt-in, because it starts a background subscription: only the host that reacts to
        /// events (the real-time service) calls it.
        /// </summary>
        /// <remarks>
        /// Requires an <see cref="IIntegrationEventHandler"/> registration (provided by the host) and an
        /// <see cref="IConnection"/> registration.
        /// </remarks>
        public IServiceCollection AddFargoIntegrationEventConsumer(IConfiguration configuration)
        {
            services
            .AddOptions<RabbitMqConsumerOptions>()
            .Bind(configuration.GetSection(RabbitMqConsumerOptions.SectionName))
            .ValidateDataAnnotations();

            services.TryAddSingleton(TimeProvider.System);

            // The connection is resolved on each subscribe attempt, so the host
            // starts even while the broker is down.
            services.AddHostedService(sp => new RabbitMqIntegrationEventConsumer(
                () => sp.GetRequiredService<IConnection>(),
                sp.GetRequiredService<IIntegrationEventHandler>(),
                sp.GetRequiredService<IOptions<RabbitMqEventOptions>>(),
                sp.GetRequiredService<IOptions<RabbitMqConsumerOptions>>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ILogger<RabbitMqIntegrationEventConsumer>>()));

            return services;
        }

        /// <summary>
        /// Registers <see cref="RabbitMqInboxConsumer"/>, which applies the commands producers publish to the inbox
        /// queue. Opt-in, like the event consumer: only the inbox worker calls it.
        /// </summary>
        /// <remarks>
        /// Requires an <see cref="IConnection"/> registration, and an <c>ICurrentActor</c> and <c>IRequestContext</c>
        /// that resolve to the scoped <c>InboxExecutionContext</c>.
        /// </remarks>
        public IServiceCollection AddFargoInboxConsumer(IConfiguration configuration)
        {
            services
            .AddOptions<InboxOptions>()
            .Bind(configuration.GetSection(InboxOptions.SectionName))
            .ValidateDataAnnotations();

            services
            .AddOptions<RabbitMqConsumerOptions>()
            .Bind(configuration.GetSection(RabbitMqConsumerOptions.SectionName))
            .ValidateDataAnnotations();

            services.TryAddSingleton(TimeProvider.System);

            services.AddHostedService(sp => new RabbitMqInboxConsumer(
                () => sp.GetRequiredService<IConnection>(),
                sp.GetRequiredService<IServiceScopeFactory>(),
                sp.GetRequiredService<IOptions<InboxOptions>>(),
                sp.GetRequiredService<IOptions<RabbitMqConsumerOptions>>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ILogger<RabbitMqInboxConsumer>>()));

            return services;
        }
    }
}

using Fargo.Application.Idempotency;
using Fargo.RestApi.Endpoints;

namespace Fargo.RestApi.Hosting;

public static class IdempotencyExtensions
{
    /// <summary>
    /// Binds the <c>Idempotency</c> section and fails at startup when it is not usable.
    /// </summary>
    public static IServiceCollection AddFargoIdempotency(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<IdempotencyOptions>()
            .Bind(configuration.GetSection(IdempotencyOptions.SectionName))
            .Validate(options => options.Retention > TimeSpan.Zero, "Idempotency:Retention must be greater than zero.")
            .ValidateOnStart();

        return services;
    }

    /// <summary>
    /// Adds the <c>Idempotency-Replayed</c> header to any response the idempotency decorator answered from a
    /// stored result, for every endpoint, so an endpoint does not have to set it itself.
    /// </summary>
    public static IApplicationBuilder UseFargoIdempotency(this IApplicationBuilder app)
        => app.Use((context, next) =>
        {
            // The decision is made deep in the application layer and reported on the scoped outcome; the header
            // is written when the response starts, the same point the other Fargo response headers are added.
            var outcome = context.RequestServices.GetRequiredService<IdempotencyOutcome>();

            context.Response.OnStarting(() =>
            {
                if (outcome.Replayed)
                {
                    context.Response.Headers[IdempotencyEndpoints.ReplayedHeaderName] = "true";
                }

                return Task.CompletedTask;
            });

            return next(context);
        });
}

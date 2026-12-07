using Fargo.Api.Hosting;
using Microsoft.AspNetCore.Mvc;
using System.Threading.RateLimiting;

namespace Fargo.Api.RateLimiting;

public static class FargoRateLimitingExtensions
{
    public const string GeneralAuthenticatedPolicy = "general-authenticated";
    public const string IdentityLoginPolicy = "identity-login";
    public const string IdentityRefreshPolicy = "identity-refresh";
    public const string IdentityDefaultPolicy = "identity-default";
    public const string DiscoveryPolicy = "discovery";

    public static IServiceCollection AddFargoRateLimiter(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services
            .AddOptions<RateLimitingOptions>()
            .Bind(configuration.GetSection(RateLimitingOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var options = configuration
            .GetSection(RateLimitingOptions.SectionName)
            .Get<RateLimitingOptions>() ?? new RateLimitingOptions();

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Emit a Retry-After header so clients (including the Fargo CLI) know
            // how long to wait before retrying, and a problem details body like every other error.
            limiter.OnRejected = async (context, cancellationToken) =>
            {
                var httpContext = context.HttpContext;

                var detail = "Too many requests. Try again later.";

                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    httpContext.Response.SetRetryAfter(retryAfter);

                    detail = $"Too many requests. Try again in {httpContext.Response.Headers.RetryAfter} seconds.";
                }

                await httpContext.RequestServices
                    .GetRequiredService<IProblemDetailsService>()
                    .TryWriteAsync(new ProblemDetailsContext
                    {
                        HttpContext = httpContext,
                        ProblemDetails = new ProblemDetails
                        {
                            Status = StatusCodes.Status429TooManyRequests,
                            Title = "Too many requests.",
                            Detail = detail,
                        },
                    });
            };

            // When disabled, register the named policies as no-op limiters so the
            // RequireRateLimiting(...) calls on endpoints still resolve.
            if (!options.Enabled)
            {
                AddNoOpPolicy(limiter, GeneralAuthenticatedPolicy);
                AddNoOpPolicy(limiter, IdentityLoginPolicy);
                AddNoOpPolicy(limiter, IdentityRefreshPolicy);
                AddNoOpPolicy(limiter, IdentityDefaultPolicy);
                AddNoOpPolicy(limiter, DiscoveryPolicy);
                return;
            }

            // Global backstop, partitioned by client IP.
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(
                context => FixedWindow(GetClientIp(context), options.Global));

            // General authenticated endpoints, partitioned by the authenticated
            // user, falling back to the client IP when the identity name is
            // unavailable.
            limiter.AddPolicy(GeneralAuthenticatedPolicy, context =>
                FixedWindow(
                    context.User.Identity?.Name ?? GetClientIp(context),
                    options.GeneralAuthenticated));

            limiter.AddPolicy(IdentityLoginPolicy, context =>
                FixedWindow(GetClientIp(context), options.IdentityLogin));

            limiter.AddPolicy(IdentityRefreshPolicy, context =>
                FixedWindow(GetClientIp(context), options.IdentityRefresh));

            limiter.AddPolicy(IdentityDefaultPolicy, context =>
                FixedWindow(GetClientIp(context), options.IdentityDefault));

            limiter.AddPolicy(DiscoveryPolicy, context =>
                FixedWindow(GetClientIp(context), options.Discovery));
        });

        return services;
    }

    private static RateLimitPartition<string> FixedWindow(string partitionKey, RateLimitPolicyOptions policy)
        => RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = policy.PermitLimit,
                Window = policy.Window,
                QueueLimit = policy.QueueLimit,
            });

    private static void AddNoOpPolicy(
        Microsoft.AspNetCore.RateLimiting.RateLimiterOptions limiter,
        string policyName)
        => limiter.AddPolicy(policyName, _ => RateLimitPartition.GetNoLimiter("disabled"));

    private static string GetClientIp(HttpContext context)
        => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}

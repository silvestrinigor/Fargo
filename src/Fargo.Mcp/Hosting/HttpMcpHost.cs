using Fargo.Client.Extensions;
using Fargo.Mcp.Configuration;
using Fargo.ServiceDefaults;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Mcp.Hosting;

/// <summary>
/// Hosts the MCP server over Streamable HTTP at <c>/mcp</c>. Every request must
/// carry the caller's Fargo access token as <c>Authorization: Bearer</c>; the
/// Fargo client, token store and authenticator are scoped per request.
/// Listen addresses follow the standard ASP.NET Core settings
/// (<c>--urls</c> / <c>ASPNETCORE_URLS</c>).
/// </summary>
internal static class HttpMcpHost
{
    public const string DefaultUrl = "http://localhost:5290";

    public static async Task RunAsync(string[] args, FargoMcpOptions options)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Telemetry, health checks, service discovery and HTTP resilience, like the other Fargo services. Only the
        // HTTP host gets them: it is the one Aspire runs, while stdio is a local tool for a single user.
        builder.AddFargoServiceDefaults();

        // Bind the default address only when no address was provided. An orchestrator (Aspire) or the environment may
        // set the port via --urls, ASPNETCORE_URLS, ASPNETCORE_HTTP_PORTS or ASPNETCORE_HTTPS_PORTS; honour it instead
        // of forcing the default.
        var addressConfigured =
            !string.IsNullOrWhiteSpace(builder.Configuration["urls"])
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS"))
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS"))
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_HTTPS_PORTS"));

        if (!addressConfigured)
        {
            builder.WebHost.UseUrls(DefaultUrl);
        }

        builder.Services.AddHttpContextAccessor();

        builder.Services.AddFargo(options.Server);

        builder.Services.AddLlmClientHeader();

        builder.Services.AddScopedFargoAuthentication(options);

        builder.Services
            .AddMcpServer()
            // Stateless: no server-side session, so each request is independent
            // and always runs with the token it was sent with.
            .WithHttpTransport(http => http.Stateless = true)
            .WithToolsFromAssembly();

        var app = builder.Build();

        // Health and liveness probes for the orchestrator (Aspire). They carry no token and touch no Fargo data, so
        // they are exempt from the bearer-token guard below.
        app.MapFargoDefaultEndpoints();

        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/health") || context.Request.Path.StartsWithSegments("/alive"))
            {
                await next();
                return;
            }

            if (BearerToken.Parse(context.Request.Headers.Authorization.ToString()) is null)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.Headers.WWWAuthenticate = "Bearer";
                return;
            }

            await next();
        });

        app.MapMcp("/mcp");

        await app.RunAsync();
    }
}

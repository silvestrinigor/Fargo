using Fargo.Application.DependencyInjection;
using Fargo.Infrastructure.DependencyInjection;
using Fargo.Infrastructure.Persistence;
using Fargo.RestApi.Endpoints;
using Fargo.RestApi.ExceptionHandlers;
using Fargo.RestApi.Hosting;
using Fargo.RestApi.JsonConverters;
using Fargo.RestApi.RateLimiting;
using Fargo.RestApi.Versioning;
using Fargo.ServiceDefaults;
using Microsoft.AspNetCore.Authentication.JwtBearer;

var builder = WebApplication.CreateBuilder(args);

builder.AddFargoServiceDefaults();

builder.Services.AddResponseCompression();

builder.Services.AddFargoApiVersioning();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.AddFargoJsonConverters());

builder.Services.AddFargoApplication();

builder.Services.AddFargoInfrastructure(builder.Configuration);

builder.Services
.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
.AddJwtBearer();

builder.Services.AddAuthorization();

builder.Services.AddFargoExceptionHandler();

builder.Services.AddFargoProblemDetails();

builder.Services.AddFargoRateLimiter(builder.Configuration);

builder.Services.AddFargoIdempotency(builder.Configuration);

builder.Services.AddFargoForwardedHeaders(builder.Configuration);

builder.Services.AddHealthChecks().AddDbContextCheck<FargoDbContext>();

var app = builder.Build();

app.UseFargoResponseHeaders();

// Adds the Idempotency-Replayed header to any response answered from a stored result, so each endpoint does
// not have to set it. Runs early, like the other response-header middleware, and writes on response start.
app.UseFargoIdempotency();

// Must run first so the real client IP and scheme (from the proxy) are seen by
// HTTPS redirection, authentication, and the rate limiter. No-op unless enabled
// in configuration (i.e. when actually deployed behind a proxy).
app.UseFargoForwardedHeaders();

app.UseExceptionHandler();

app.UseResponseCompression();

app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().WithDocumentPerVersion();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseAuthentication();

app.UseAuthorization();

app.UseRateLimiter();

app.MapArticleEndpoints();

app.MapItemEndpoints();


app.MapArticleEventEndpoints();

app.MapUserEventEndpoints();

app.MapUserGroupEventEndpoints();

app.MapServiceAccountEventEndpoints();

app.MapPartitionEventEndpoints();

app.MapItemEventEndpoints();
app.MapStockEventEndpoints();

app.MapEventEndpoints();

app.MapSettingEndpoints();

app.MapUserEndpoints();

app.MapUserGroupEndpoints();

app.MapPartitionEndpoints();
app.MapEntityEndpoints();

app.MapIdentityEndpoints();

app.MapAuditLogEndpoints();

app.MapMetadataEndpoints();

app.MapServiceAccountEndpoints();

app.MapSupplyOrderEndpoints();

app.MapFargoDefaultEndpoints();

// Fail fast at startup if the JWT signing configuration is missing or weak, so
// the app never serves traffic with an insecure key. Skipped only during
// build-time OpenAPI document generation, which hosts the app through the
// "GetDocument.Insider" tool and runs without the JWT secret configured.
if (!string.Equals(
        System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name,
        "GetDocument.Insider",
        StringComparison.Ordinal))
{
    _ = app.Services
        .GetRequiredService<Microsoft.Extensions.Options.IOptions<Fargo.Infrastructure.Security.JwtOptions>>()
        .Value;
}

app.Run();

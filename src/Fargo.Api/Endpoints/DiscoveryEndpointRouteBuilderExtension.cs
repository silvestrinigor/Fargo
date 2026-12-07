using Fargo.Api.Discovery;
using Fargo.Api.RateLimiting;
using Fargo.Api.Versioning;
using Fargo.Infrastructure.Messaging;
using Fargo.Realtime.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Fargo.Api.Endpoints;

public static class DiscoveryEndpointRouteBuilderExtension
{
    public static void MapFargoDiscovery(this IEndpointRouteBuilder builder)
    {
        // Outside the versioned routes, because a client reads it before it knows anything about the server. It is
        // read with a hand-written client, so it stays out of the OpenAPI document and the generated client.
        builder
        .MapGet(FargoDiscovery.Path, GetPublicDocument)
        .AllowAnonymous()
        .RequireRateLimiting(FargoRateLimitingExtensions.DiscoveryPolicy)
        .ExcludeFromDescription();

        builder
        .MapVersionedGroup("Discovery", "/discovery")
        .RequireAuthorization()
        .WithTags("Discovery")
        .RequireRateLimiting(FargoRateLimitingExtensions.GeneralAuthenticatedPolicy)
        .MapGet("", GetServerDocument)
        .WithName("GetServerDiscovery")
        .WithSummary("Gets the server version and the messaging names")
        .WithDescription(
            "Returns the version of the server and the names an integrator needs to exchange messages with it: the "
            + "integration events exchange, their schema version and entity types, and the inbox exchange, queue and "
            + "message types. It holds no broker address and no credentials. The addresses of the services are in the "
            + $"public document at {FargoDiscovery.Path}.")
        .Produces<ServerDiscoveryDto>(StatusCodes.Status200OK);
    }

    private static Ok<FargoDiscoveryDocument> GetPublicDocument(
        HttpContext httpContext,
        IOptions<DiscoveryOptions> options,
        RealtimeStatusProbe realtimeStatus)
    {
        var request = httpContext.Request;
        var requestBaseUrl = new Uri($"{request.Scheme}://{request.Host}{request.PathBase}/");

        // Short, because the real-time status in it changes.
        httpContext.Response.Headers.CacheControl = "public, max-age=30";

        return TypedResults.Ok(DiscoveryDocuments.CreatePublic(options.Value, requestBaseUrl, realtimeStatus.GetStatus));
    }

    private static Ok<ServerDiscoveryDto> GetServerDocument(
        IOptions<RabbitMqEventOptions> events,
        IOptions<InboxOptions> inbox)
        => TypedResults.Ok(DiscoveryDocuments.CreateServer(DiscoveryDocuments.ServerVersion, events.Value, inbox.Value));
}

using Fargo.Client.Authentication;
using Fargo.Client.ErrorHandling;
using Fargo.Client.Factories;
using Fargo.Client.Realtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Kiota.Abstractions.Authentication;

namespace Fargo.Client.Extensions;

public static class DependencyInjectionExtension
{
    /// <summary>
    /// Registers the API client, the token store and the token source for the API at <paramref name="apiAddress"/>.
    /// </summary>
    /// <remarks>
    /// The real-time service has its own address: register it with <c>AddFargoRealtimeClient</c> or create a
    /// <c>FargoRealtimeClient</c> directly. It registers the token provider the real-time client uses. A per-process override of the API address, such as an <c>--api-server</c>
    /// option, is set on <see cref="ClientConnectionContext.ApiAddressOverride"/> before the first request.
    /// </remarks>
    public static IServiceCollection AddFargo(this IServiceCollection services, Uri apiAddress)
    {
        ArgumentNullException.ThrowIfNull(apiAddress);

        services.AddSingleton<ClientConnectionContext>();

        Func<IServiceProvider, Uri> address =
            sp => sp.GetRequiredService<ClientConnectionContext>().ApiAddressOverride ?? apiAddress;

        services.AddKiotaHandlers();

        // Token store, refresher and access-token source. The refresher follows
        // the same address as the API client.
        services.AddFargoClientAuthentication(address);

        services.AddTransient<ProblemDetailsHandler>();

        services.AddSingleton<IAccessTokenProvider, FargoAccessTokenProvider>();

        services.AddSingleton<IAuthenticationProvider>(sp =>
        {
            var accessTokenProvider = sp.GetRequiredService<IAccessTokenProvider>();

            return new BaseBearerTokenAuthenticationProvider(accessTokenProvider);
        });

        var apiBuilder = services.AddHttpClient<FargoClientFactory>((sp, client) =>
        {
            client.BaseAddress = address(sp);
        });

        // Registered before the Kiota handlers so it is the outermost of them and
        // sees the final response, letting it translate error statuses into typed
        // exceptions before Kiota raises its generic ApiException.
        apiBuilder
            .AddHttpMessageHandler<ProblemDetailsHandler>()
            .AttachKiotaHandlers();

        services.AddTransient(sp => sp.GetRequiredService<FargoClientFactory>().GetClient());

        // The token source of the HTTP client is the token source of the real-time connection too.
        services.TryAddSingleton<IFargoRealtimeAccessTokenProvider>(sp =>
            new DelegateRealtimeAccessTokenProvider(sp.GetRequiredService<IFargoAccessTokenSource>().GetAccessTokenAsync));

        return services;
    }
}

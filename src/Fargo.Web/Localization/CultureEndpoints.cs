using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Options;

namespace Fargo.Web.Localization;

/// <summary>
/// Changes the language. Blazor Server fixes the culture for the life of a circuit, so the choice is stored in the
/// culture cookie and the page is loaded again.
/// </summary>
public static class CultureEndpoints
{
    public static IEndpointRouteBuilder MapCultureEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/culture/set", (string culture, string? redirectUri, HttpContext http, IOptions<RequestLocalizationOptions> options) =>
        {
            var supported = options.Value.SupportedUICultures?.Any(c => string.Equals(c.Name, culture, StringComparison.OrdinalIgnoreCase)) ?? false;

            if (supported)
            {
                http.Response.Cookies.Append(
                    CookieRequestCultureProvider.DefaultCookieName,
                    CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
                    new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, SameSite = SameSiteMode.Lax, Secure = true });
            }

            return Results.LocalRedirect(SafeLocal(redirectUri));
        });

        return app;
    }

    private static string SafeLocal(string? uri)
        => !string.IsNullOrEmpty(uri) && uri.StartsWith('/') && !uri.StartsWith("//") && !uri.StartsWith("/\\") ? uri : "/";
}

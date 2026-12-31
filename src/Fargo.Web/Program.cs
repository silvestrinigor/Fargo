using Fargo.Client.Extensions;
using Fargo.ServiceDefaults;
using Fargo.Web.Account;
using Fargo.Web.Articles;
using Fargo.Web.Authentication;
using Fargo.Web.Chat;
using Fargo.Web.Common;
using Fargo.Web.Components;
using Fargo.Web.Components.Layout;
using Fargo.Web.Items;
using Fargo.Web.Localization;
using Fargo.Web.Partitions;
using Fargo.Web.ServiceAccounts;
using Fargo.Web.Users;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.FluentUI.AspNetCore.Components;

var builder = WebApplication.CreateBuilder(args);

builder.AddFargoServiceDefaults();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddFluentUIComponents();

// Localization: the UI text lives in Resources/*.resx. English is the only shipped language; Development also offers
// a pseudo-language that exposes text not moved to resources (see Localization/Cultures).
builder.Services.AddLocalization();

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<Microsoft.Extensions.Localization.ResourceManagerStringLocalizerFactory>();
    builder.Services.Replace(ServiceDescriptor.Singleton<Microsoft.Extensions.Localization.IStringLocalizerFactory>(sp =>
        new PseudoStringLocalizerFactory(sp.GetRequiredService<Microsoft.Extensions.Localization.ResourceManagerStringLocalizerFactory>())));
}

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var cultures = Cultures.Supported(builder.Environment.IsDevelopment());

    options.SetDefaultCulture(Cultures.Default)
        .AddSupportedCultures([.. cultures])
        .AddSupportedUICultures([.. cultures]);

    // The culture cookie first (the language picker), then the browser, then English.
    options.RequestCultureProviders =
    [
        new Microsoft.AspNetCore.Localization.CookieRequestCultureProvider(),
        new Microsoft.AspNetCore.Localization.AcceptLanguageHeaderRequestCultureProvider()
    ];
});

// Distributed session storage. Under Aspire the "fargo-redis" resource backs it,
// so sessions survive a restart and work across instances. Without a Redis
// connection (a bare `dotnet run`) it falls back to an in-memory cache so the
// app still starts for local checks.
if (!string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("fargo-redis")))
{
    builder.AddRedisDistributedCache("fargo-redis");
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/login";
        options.ExpireTimeSpan = AuthConstants.SessionLifetime;
        options.SlidingExpiration = true;
        options.Cookie.Name = "Fargo.Web.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    });

builder.Services.AddAuthorization();

builder.Services.AddCascadingAuthenticationState();

// The typed Fargo API client. The address is resolved by Aspire service
// discovery; the standard resilience handler is applied by the service defaults.
builder.Services.AddFargo(new Uri("https+http://fargo-api"));

// Singleton: it only wraps the distributed cache, and the per-session client factory below needs it.
builder.Services.AddSingleton<TokenSessionStore>();

builder.Services.AddMemoryCache();

// Per-user API access: each session sends and refreshes its own tokens.
builder.Services.AddSingleton<UserFargoClients>();

builder.Services.AddScoped<CurrentUserApi>();

builder.Services.AddScoped<UserAccessService>();

builder.Services.AddScoped<NameResolver>();

builder.Services.AddScoped<CreatedEntities>();

builder.Services.AddScoped<ThemeState>();

builder.Services.AddScoped<ApiErrors>();

builder.Services.AddScoped<ArticleService>();

builder.Services.AddScoped<PartitionService>();

builder.Services.AddScoped<PartitionEntitiesService>();

builder.Services.AddScoped<Fargo.Web.Events.EventService>();

builder.Services.AddScoped<Fargo.Web.Events.EventTypeText>();

builder.Services.AddScoped<Fargo.Web.Audit.AuditService>();

builder.Services.AddScoped<Fargo.Web.Audit.AuditCatalog>();

builder.Services.AddScoped<UserService>();

builder.Services.AddScoped<ItemService>();

builder.Services.AddScoped<StockEventService>();

builder.Services.AddScoped<Fargo.Web.SupplyOrders.SupplyOrderService>();

builder.Services.AddScoped<ServiceAccountService>();

builder.Services.AddScoped<Fargo.Web.Settings.SystemSettingsService>();

builder.Services.AddScoped<CreateDialogLauncher>();

builder.Services.AddScoped<AccountService>();

builder.Services.AddScoped<PasswordRenewalService>();

builder.Services.AddScoped<FargoLoginService>();

// AI chat assistant. The options are always bound so the UI can tell whether the feature is on; the chat services
// (model client, MCP connection) are registered only when it is enabled, so the app runs unchanged when it is off.
builder.Services.Configure<ChatFeatureOptions>(builder.Configuration.GetSection(ChatFeatureOptions.SectionName));

if (builder.Configuration.GetValue($"{ChatFeatureOptions.SectionName}:{nameof(ChatFeatureOptions.Enabled)}", false))
{
    builder.Services.AddFargoChat(builder.Configuration);
}

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseHttpsRedirection();

app.UseRequestLocalization();

app.UseAuthentication();

app.UseAuthorization();

app.UseAntiforgery();

app.MapStaticAssets();

app.MapAccountEndpoints();

app.MapCultureEndpoints();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapFargoDefaultEndpoints();

app.Run();

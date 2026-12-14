# Plan: Fargo.Web (Blazor + Fluent UI), first feature Login

## Implementation status (done)

The login increment is implemented, builds clean, and was verified running:
`/login` serves the Fluent UI form (HTTP 200), the protected `/` redirects an
unauthenticated visitor to `/login`, and `/health` reports Healthy.

Delivered:
- `src/Fargo.Web` Blazor Web App (Interactive Server, net10.0), added to
  `Fargo.slnx`.
- Fluent UI pinned to **4.14.5** (latest v4 stable). Note: the CLI now resolves
  the newest stable to **v5.1.0**; v4 was pinned on purpose per the decision.
  Icons are referenced through namespace aliases (`RegularIcons`, `FilledIcons`)
  because this build nests them under `...Icons.Regular.Size20` etc.
- Cookie auth + per-user session tokens in `IDistributedCache`
  (Redis under Aspire; in-memory fallback for a bare `dotnet run`).
- Login flow: interactive Fluent form -> `FargoLoginService` validates against
  the API and parks tokens under a one-time ticket -> `/account/signin` endpoint
  redeems the ticket, builds the cookie principal from the JWT, and signs in.
  `/account/signout` revokes the refresh token (best effort) and clears the cookie.
- Aspire-style shell: `MainLayout` (header + nav rail + footer, .NET violet
  accent, dark theme) and a dedicated `EmptyLayout` for the login page.
- AppHost: added a `fargo-redis` resource and the `fargo-web` project, which
  references the API and Redis.

### Follow-ups not in this increment
- Authenticated data calls: the Fargo client is registered with its default
  (process-wide singleton) token store, which is correct for the anonymous login
  call but not for per-user authenticated requests. Wiring the Kiota client to a
  per-user/scoped `ITokenStore` backed by `TokenSessionStore` (and
  `UseFargoRefreshingAccessTokens`) is the next step, needed by the first feature
  that reads user-scoped data.
- `tests/Fargo.Web.Tests` (bUnit) for the login component.

---


## Goal

Add a new `Fargo.Web` front end to the solution: a Blazor Web App using the
official Microsoft Fluent UI Blazor components
(`Microsoft.FluentUI.AspNetCore.Components`), styled to match the look of the
.NET Aspire dashboard (dark/light Fluent theme, left nav rail + top bar, accent
color, dense data layout). The first delivered feature is user login against the
existing `POST v1/identity/login` endpoint, wired through the existing
`Fargo.Client` library and orchestrated by the Aspire AppHost.

## What already exists (reuse, don't rebuild)

- **API**: `Fargo.RestApi` exposes `v1/identity/login` taking
  `IdentityLoginDto { Nameid, Password }` and returning
  `IdentityAuthResultDto { AccessToken, RefreshToken, ExpiresAt }`. Also
  `/refresh`, `/logout`, `/password`. JWT bearer auth. Login is rate-limited
  (`identity-login`).
- **Client**: `Fargo.Client` provides `AddFargo(Uri apiAddress)`, the Kiota
  `FargoApiClient` (`client.V1.Identity.Login.PostAsync(dto, ...)`), an
  `ITokenStore`, `IFargoAccessTokenSource`, `FargoTokenRefresher`, and typed
  error handling (`FargoApiException` + problem details).
- **Orchestration**: `Fargo.AppHost` (Aspire 17, .NET 10) already runs
  `fargo-api`, Postgres, RabbitMQ, migrator, initializer, workers.
- **ServiceDefaults**: `Fargo.ServiceDefaults` (`AddFargoServiceDefaults`) for
  OpenTelemetry, health checks, service discovery, HTTP resilience.

## Key design decisions

1. **Render mode: Interactive Server.** Matches the Aspire dashboard (Blazor
   Server), keeps tokens on the server (never shipped to the browser), and is the
   simplest fit for cookie-based auth. No WASM project for now.

2. **Auth model: cookie auth in the web app, JWT held server-side.**
   - On login, the server calls the API, and on success issues its own
     authentication **cookie** carrying a `ClaimsPrincipal` built from the JWT
     claims (sub/nameid, roles/permissions, expiry).
   - The Fargo access/refresh tokens are stored **server-side, per user**, not in
     the cookie.
   - Rationale: the default `Fargo.Client` `TokenStore` is a process-wide
     singleton (correct for the single-user CLI, wrong for a multi-user web
     server). The web app must register a **scoped / per-user `ITokenStore`** so
     one user's tokens never leak into another's requests.

3. **Per-user token store.** Implement `ScopedTokenStore : ITokenStore` resolved
   per circuit/user (keyed by the authenticated user id), backing onto a
   server-side cache. Register it to replace the singleton default, then call
   `UseFargoRefreshingAccessTokens()` so the client auto-refreshes before expiry.

4. **API address via Aspire service discovery.** AppHost adds the web project
   with `.WithReference(api)`; the web app resolves the API base address from the
   injected `services__fargo-api__https__0` config (`https+http://fargo-api`),
   passed to `AddFargo(...)`.

5. **Fluent UI version.** Use the current stable `Microsoft.FluentUI.AspNetCore.Components`
   compatible with .NET 10 (4.x line; evaluate v5 if we want the newest at build
   time). Add the Icons package for nav/toolbar glyphs.

## Project layout

```
src/Fargo.Web/
  Fargo.Web.csproj                 # Microsoft.NET.Sdk.Web, net10.0, Blazor Web App
  Program.cs                       # DI: ServiceDefaults, FluentUI, AddFargo, auth, token store
  appsettings.json / .Development.json
  Components/
    App.razor                      # root document, FluentUI web assets
    Routes.razor
    _Imports.razor
    Layout/
      MainLayout.razor             # FluentLayout: header bar + FluentNavMenu rail (Aspire look)
      NavMenu.razor
    Pages/
      Login.razor                  # /login - the first feature
      Home.razor                   # /  - placeholder landing after login
      Error.razor
  Authentication/
    FargoAuthenticationStateProvider.cs   # ClaimsPrincipal from cookie/JWT
    ScopedTokenStore.cs                   # per-user ITokenStore
    LoginService.cs                       # calls API, stores tokens, signs in cookie
    JwtClaims.cs                          # parse JWT -> claims
  wwwroot/
    app.css                        # theme overrides to match Aspire accent/spacing
```

Register in `Fargo.slnx`.

## Implementation steps

### 1. Scaffold the project
- Create `src/Fargo.Web` as a Blazor Web App (Interactive Server, no WASM),
  `net10.0`, `Nullable` + `ImplicitUsings` enabled (match repo conventions).
- Reference `Fargo.ServiceDefaults` and `Fargo.Client`.
- Add `Microsoft.FluentUI.AspNetCore.Components` (+ `.Icons`).
- Add the project to `Fargo.slnx`.

### 2. Wire up hosting and Fluent UI
- `Program.cs`: `builder.AddFargoServiceDefaults();`
  `builder.Services.AddFluentUIComponents();`
  `builder.Services.AddRazorComponents().AddInteractiveServerComponents();`
- `App.razor`: include the FluentUI stylesheet/script and a root `FluentProvider`
  with the dark+accent theme. `MapDefaultEndpoints()` / health from ServiceDefaults.

### 3. Register the Fargo client + auth
- Resolve the API base address from configuration (Aspire service discovery) and
  call `services.AddFargo(apiAddress)`.
- Register `ScopedTokenStore` to replace the default singleton `ITokenStore`;
  call `UseFargoRefreshingAccessTokens()`.
- Add cookie authentication + authorization, `FargoAuthenticationStateProvider`,
  `<CascadingAuthenticationState>` and `<AuthorizeRouteView>` in `Routes.razor`.

### 4. Build the Aspire-style shell
- `MainLayout.razor`: top header (product name, user menu / sign-out) + left
  `FluentNavMenu` rail, main content region. Match Aspire spacing, accent color,
  and dark theme by default with a light toggle.
- `NavMenu.razor`: Home entry now; room for Items/Articles/Users later.

### 5. Login feature (`/login`)
- `FluentCard` centered on the page with `FluentTextField` (username, bound to
  `Nameid`), password `FluentTextField` (type=password), a sign-in
  `FluentButton`, and a `FluentMessageBar` for errors.
- `EditForm` + `DataAnnotations` validation (both fields required).
- On submit, `LoginService.LoginAsync`:
  - `await client.V1.Identity.Login.PostAsync(new IdentityLoginDto { Nameid, Password })`.
  - On success: store tokens in the per-user `ITokenStore`, build the
    `ClaimsPrincipal` from the JWT, issue the auth cookie, redirect to `/`.
  - On `FargoApiException` (401/429/etc.): show a friendly message in the
    message bar (bad credentials, rate limited, server unreachable).
- Protect all other pages with `[Authorize]`; unauthenticated users redirect to
  `/login`.

### 6. Logout
- User menu action calls `v1/identity/logout` with the refresh token, clears the
  per-user token store, signs out the cookie.

### 7. Add to AppHost
In `AppHost.cs`:
```csharp
var api = builder.AddProject<Projects.Fargo_RestApi>("fargo-api") /* existing */;
builder.AddProject<Projects.Fargo_Web>("fargo-web")
    .WithExternalHttpEndpoints()
    .WithReference(api)
    .WaitFor(api);
```
(Capture the existing `fargo-api` registration in a variable to reference it.)

### 8. Verify
- `dotnet build` the solution.
- `dotnet run` the AppHost; from the dashboard open `fargo-web`.
- Log in with a seeded user (from `Fargo.Initializer`); confirm redirect, user
  menu, and that an authenticated API call succeeds using the stored token.
- Check wrong-password and rate-limit paths show the expected message.

## Testing

- Add `tests/Fargo.Web.Tests` (bUnit) for the `Login` component: validation
  blocks empty fields; a faked `LoginService` success redirects; a failure shows
  the message bar. Keep it consistent with the other test projects in `Fargo.slnx`.

## Out of scope (future features)

- Item/Article/User/Partition management pages.
- Real-time updates via `Fargo.Client` SignalR (`AddFargoRealtimeClient`).
- Remember-me / persistent sessions, password change UI, service-account tooling.

## Decisions (confirmed)

1. Render mode: **Interactive Server**.
2. Fluent UI: **stable v4** (4.x line, .NET 10 compatible).
3. Session persistence: **distributed cache** — Redis via Aspire
   (`Aspire.Hosting.Redis` in the AppHost, `Aspire.StackExchange.Redis.DistributedCaching`
   in the web app). The per-user `ITokenStore` persists to `IDistributedCache`,
   so sessions survive app restarts and scale across instances.

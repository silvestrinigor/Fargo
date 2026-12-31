# Upgrade Fargo from .NET 10 to .NET 11

A self-contained execution plan. It captures the repo state as of writing so a
fresh context can act without re-scanning. Verify the "current state" snapshot
is still accurate before starting (`git pull` first).

## The one gating fact

.NET 11 is the **STS** release after .NET 10 (LTS). The TFM bump itself is
mechanical; the upgrade is bounded by **dependency readiness**, above all the
**Npgsql EF Core provider**, **Aspire**, and **Fluent UI Blazor** having
net11-compatible builds. Do **not** start Phase 2 until Phase 0 passes.

Decide up front: are we targeting **net11 GA** or a **preview**? That changes
the readiness bar and risk tolerance.

---

## Current state snapshot (verify before starting)

- **Projects:** 29, all `<TargetFramework>net10.0</TargetFramework>`.
  - Source (16): Fargo.AppHost, Application, Cli, Client, Core, InboxWorker,
    Infrastructure, Initializer, Maintenance, Mcp, Migrator, OutboxRelay,
    RealtimeHub, RestApi, ServiceDefaults, Web, plus SimulationWorker.
  - Tests (12): Application, Cli, Client, Core, Infrastructure, Maintenance,
    Mcp, OutboxRelay, RealtimeHub, RestApi, Web + the WorkflowTest driver.
- **No `global.json`** — the SDK floats to whatever is installed (not
  reproducible).
- **No central package management** — versions live in each `.csproj`.
  `Directory.Build.props` only sets authorship/packaging, not a TFM or versions.
- **No in-repo Dockerfiles** — container images are Aspire-managed.
- **CI:** `.github/workflows/docs.yml` and `release.yml` both pin
  `dotnet-version: '10.0.x'`.

### Key dependency versions today

| Package (family) | Current | Target line | Notes |
|---|---|---|---|
| Microsoft.EntityFrameworkCore (+ Relational/Design/InMemory) | 10.0.10 | 11.0.x | Framework-versioned with .NET |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.3 | 11.0.x | **Hard blocker** — data layer waits on this |
| Microsoft.AspNetCore.* (JwtBearer, OpenApi, SignalR.Client, TestHost, ApiDescription.Server) | 10.0.x | 11.0.x | Framework-versioned |
| Microsoft.Extensions.* (DI, Hosting, Http, Options, Logging, Caching.Hybrid, HealthChecks.EFCore) | mostly 10.0.x | 11.0.x | A few already on independent 11.x lines (AI 11.1.0, TimeProvider.Testing 11.0.0) |
| Microsoft.Extensions.Http.Resilience / ServiceDiscovery | 10.8.0 | match net11 | Independently versioned |
| Aspire.Hosting.* / Aspire.* components | 17.0.x | net11-compatible | **Blocker** — AppHost + all components must match |
| Microsoft.FluentUI.AspNetCore.Components(.Icons) | 4.14.5 (verify) | net11-compatible | See discrepancy note below; a major bump is its own breaking-change set |
| Microsoft.Kiota.* | 2.0.0 | net11-tested | Generated client; regenerate if OpenAPI changes |
| Npgsql / OpenTelemetry.* | 1.17.0 (OTel) | net11-tested | Usually painless |
| ModelContextProtocol.AspNetCore | 2.2.0 | net11-tested | |
| Testcontainers.* | 4.16.0 | net11-tested | |
| xunit / xunit.runner.visualstudio | 2.9.3 / 3.1.5 | net11-tested | |

**Fluent UI discrepancy to resolve in Phase 0:** the `.csproj` references
`4.14.5`, but v5 assets (`microsoft.fluentui.aspnetcore.components/5.1.0`) are
present in the NuGet cache. Confirm the actually-restored version — it changes
how much UI breaking-change work Phase 4 carries.

Also align the already-mixed `Microsoft.Extensions.DependencyInjection`
references (`10.0.11` and `10.0.15` both appear) while bumping.

---

## Phase 0 — Readiness gate (decides the start date)

Build a matrix: package -> current -> target -> available (yes/no/date). Every
runtime-critical dependency must have a net11 build:

- [ ] Npgsql.EntityFrameworkCore.PostgreSQL 11.x
- [ ] Microsoft.EntityFrameworkCore 11.x (+ Relational/Design/InMemory)
- [ ] Aspire line supporting net11 (AppHost + PostgreSQL/RabbitMQ/Redis)
- [ ] Fluent UI Blazor build supporting net11 (confirm current version first)
- [ ] ASP.NET 11.0.x, Microsoft.Extensions.* 11.x
- [ ] Kiota, OpenTelemetry, MCP, Testcontainers, xunit net11-tested

If any blocker is missing, **stop** — the bump cannot build.

## Phase 1 — Toolchain, pinned

- Install the .NET 11 SDK; confirm with `dotnet --info`.
- Add a **`global.json`** at the repo root pinning the SDK (e.g.
  `rollForward: latestFeature`) so CI and local match. Commit this first.
- Confirm the solution still builds on net10 before changing targets.

## Phase 2 — Target framework bump

- Replace `net10.0` -> `net11.0` in all 29 `.csproj` in one scripted pass, e.g.
  (PowerShell):
  ```powershell
  Get-ChildItem -Recurse -Filter *.csproj |
    Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } |
    ForEach-Object { (Get-Content $_.FullName) -replace '<TargetFramework>net10.0</TargetFramework>','<TargetFramework>net11.0</TargetFramework>' | Set-Content $_.FullName }
  ```
- Optional (separate refactor, not part of this PR): hoist `<TargetFramework>`
  into `Directory.Build.props` so future bumps are one line.
- Build; expect restore errors for not-yet-bumped packages -> Phase 3.

## Phase 3 — Dependency versions

- Bump framework packages 10.0.x/10.x -> 11.x: EF Core (+ Npgsql provider),
  ASP.NET, `Microsoft.Extensions.*`, Caching.Hybrid, Http.Resilience,
  ServiceDiscovery, HealthChecks.EFCore.
- Bump Aspire AppHost + all components together to the net11-compatible line.
- Bump independently-versioned packages only as needed (Kiota, OpenTelemetry,
  Fluent UI, Testcontainers, xunit).
- Grep every remaining `10.0.` reference and reconcile; align the mixed
  DependencyInjection versions.

## Phase 4 — Fix breaking changes (the real work)

Build, then triage by area:

- **EF Core 11:** read the breaking-changes list. Re-check LINQ translation, the
  temporal / `AsSplitQuery` container-history queries, mass/volume value
  converters, and migrations. Add a new migration only if the provider/model
  requires it; never rewrite existing migrations.
- **ASP.NET Core 11 / Blazor:** minimal APIs, auth, the SignalR hub, and the
  interactive-server `Fargo.Web` app. Watch analyzer/nullable tightening.
- **Fluent UI:** if its version moves, re-verify data grid pagination, dialogs,
  and tree selection (areas this app has already had to fix).
- **Analyzers:** decide whether new net11 warnings are errors. Infrastructure
  already carries some nullable warnings (PartitionEntity/SupplyOrder/
  ServiceAccount repositories) — baseline them, don't let them hide new ones.
- **Kiota client:** `Fargo.Client` is generated from the API's OpenAPI document.
  If ASP.NET's OpenAPI output changes, regenerate and diff.

## Phase 5 — CI and runtime

- `.github/workflows/docs.yml` and `release.yml`: `dotnet-version: '11.0.x'`
  (the `global.json` enforces the exact SDK).
- No in-repo Dockerfiles; confirm how Aspire publishes runtime images and bump
  any base-image tag where that is configured for deploy.

## Phase 6 — Validation

- `dotnet build` clean (agree whether new warnings are acceptable).
- All test projects green (the 12 listed above).
- Run the Aspire AppHost (`dotnet run --project src/Fargo.AppHost` or the repo's
  documented path) and smoke-test: REST API, the Blazor web app, SignalR
  realtime, and the `Fargo.WorkflowTest` driver against the running instance.
- Diff OpenAPI output; regenerate the Kiota client if it changed.

## Sequencing & rollback

- One branch off `develop`; land TFM + versions + fixes as a single reviewable
  PR (they do not build independently).
- Keep as **separate** PRs: the optional Fluent UI major bump, and the optional
  `Directory.Build.props` / central-package-management refactor.
- Rollback = revert the branch. The `global.json` keeps anyone still on net10
  building until merge.

## Effort

Mechanical bump: hours. Real cost is Phase 0 (waiting on Npgsql/Aspire/Fluent UI
net11 builds) and Phase 4 (EF Core + any Fluent UI breaking changes). The data
layer and the Blazor UI are the two areas most likely to need code changes.

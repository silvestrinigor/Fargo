# Fargo.Web scalability plan

Scope: `src/Fargo.Web` (Blazor **Server**, global InteractiveServer). The
question driving this: with ~10,000 users and user groups (and comparable
articles, partitions, items), does the web app hold up, and where does it not?

Short answer: **Articles is already built the scalable way; the Users / user
groups screen is not, and there are a few N+1 call patterns in the service
layer.** Nothing here needs a schema change. Most of it is web-layer work,
because the API list endpoints already expose `search`, `page`/`limit` and a
bulk `guids` filter.

Why Blazor Server matters: every rendered component and its state live in
**server memory, per connected circuit**, and the first render is streamed to
the browser over SignalR. "Load everything and render it" costs server RAM and
SignalR bandwidth that both grow with the row count *times* the number of
connected users. A pattern that feels fine with 100 rows in one tab is a
different thing at 10,000 rows across many sessions.

---

## Findings, by severity

### P0 — Users / user groups screen loads and renders the whole dataset

Path: `Components/Pages/Users.razor` -> `UserService.GetAllUsersAsync` /
`GetAllGroupsAsync` -> `Users/UserTree.cs` -> `Components/Users/UserTreePane.razor`.

- `GetAllUsersAsync` and `GetAllGroupsAsync` loop pages of `PageSize = 1000`
  and accumulate **every** user and group into memory.
- `UserTree` builds a full in-memory model; `UserTreePane` renders **one
  `FluentTreeItem` per user and per group**, each with drag/drop and
  `@onclick` handlers, inside a single `FluentTreeView`.
- Search is done in the browser (`UserTree.Filter`), so it cannot reduce what
  was loaded or rendered.
- `ExpandAll` forces every node to render at once.

At 10k users + 10k groups (and a user appears under *each* of its groups, so
rendered nodes can exceed the user count) this means tens of thousands of
stateful interactive components held server-side for every open circuit, a
large initial SignalR diff, and slow expand/search. `FluentTreeView` has no
built-in virtualization, so the DOM is not bounded either. This degrades long
before 10k.

Contrast with the good pattern already in the codebase — **Articles**
(`Components/Pages/Articles.razor`): server-side `ArticleApi.SearchAsync`,
`PageSize = 50`, incremental "load more" driven by `_hasNextPage`. The list
never holds more than what was scrolled.

### P1 — N+1 HTTP calls in `NameResolver`

`Common/NameResolver.cs` resolves each name with an individual
`GET /v1/{kind}/{guid}`. Resolving a user's groups and partitions, or the
actors of a history page, fires **one request per GUID** (parallelized with
`Task.WhenAll`, but still N round-trips and N server-side auth checks).

**Update (API now returns names inline).** The API reportedly returns reference
names in the entity query, which would remove these round-trips entirely —
better than batching. Caveat: the **generated client is stale**. In the current
`Fargo.Client/Generated/` the reference arrays are still GUID-only
(`UserDto.UserGroups` / `PartitionAccesses` are `List<Guid?>`,
`UserGroupDto.PartitionAccessRules` carries a GUID only, and
`AuthorizationSourceDto` exposes just `UserGroupGuid` / `PartitionGuid` with no
name). The entity's *own* name is already present on summaries/details
(`UserSummaryDto.Nameid`, `PartitionDto.Name`, ...). So the fix is to
**regenerate the Kiota client from the updated OpenAPI spec** and read the
inline names, instead of resolving them. `NameResolver` stays only for any
reference kind the spec still returns without a name.

If a batched fallback is ever needed, the list endpoints accept a `guids` array
filter (`Users`, `UserGroups`, `Articles`, `ServiceAccounts`); `Partitions`
exposes only `search` (no `guids`).

### P1 — `GetGroupAsync` walks the parent chain one request at a time

`UserService.GetGroupAsync` computes inherited permissions by walking
`ParentUserGroup` upward with a **sequential** `GET` per ancestor. A deep group
hierarchy means several serial round-trips on every group open. Users already
have a server-computed `ResolvedAuthorization` endpoint that avoids this;
confirm whether an equivalent exists (or can be added) for groups and use it.

### P2 — `GetGroupAsync` loads *all* partitions on every group view

Same method calls `partitionService.GetAllAsync()` (every partition the user
can see, paged by 1000) only to attach names to the group's partition rules. It
should resolve names for the **referenced** partition GUIDs via `NameResolver`
instead of pulling the entire partition set. This overlaps with the P1
NameResolver batching work.

### P2 — Other "load all" screens to keep an eye on

- `ServiceAccounts.razor` -> `AccountApi.GetAllAsync()` loads every account.
  Fine while the count is small; same unbounded shape if it grows.
- `Partitions.razor` -> `PartitionApi.GetAllAsync()` renders the full partition
  tree. This is an intentional design (the whole visible tree is loaded once),
  but it carries the same Server-render cost as Users if a tenant has very many
  partitions. Measure before assuming it is safe at scale.

### P3 — `UserAccess` carries every reachable partition GUID

`GET /v1/identity/access` returns the full set of partition GUIDs the user can
reach; `UserAccessService` holds it in a `HashSet` per session (cached 60 s).
Lookups are O(1), so this is mostly a payload/memory note, not a hot path.
Revisit only if a single user can reach a very large number of partitions.

---

## Plan

Ordered by impact. Each item is independently shippable.

### Phase 1 — Make the Users / user groups screen bounded (P0)

Goal: stop loading and rendering the entire user/group set. Pick one of two
directions; they can be combined.

**Option A — search-first, paged (lowest risk, mirrors Articles).**
- Add a `SearchUsersAsync(search, page, limit)` and `SearchGroupsAsync(...)` to
  `UserService` using the existing `search` + `page` + `limit` query params.
- Replace the eager `GetAllUsersAsync`/`GetAllGroupsAsync` tree load with a
  searched, paged list: show a capped first page, "load more" on scroll, and
  require/encourage a search term past a threshold.
- Trade-off: loses the always-on hierarchical tree view. Mitigate by keeping
  the tree only when the total count is below a safe threshold (e.g. a few
  hundred), and switching to the searched list above it.

**Option B — lazy tree (keeps hierarchy, more work, may need API support).**
- Load only root groups first; load a group's child groups and members when it
  is expanded. Needs a "children of parent group" filter on the list endpoint
  (confirm/extend the API — only `childOfAnyOfThesePartitions` exists today).
- Keep search server-side; expand only the paths returned.
- Trade-off: drag-and-drop reparenting and the "user under every group" and
  restricted-placeholder semantics get more complex with partial data.

Recommendation: ship **Option A** first (it is the proven pattern here and
needs no API change), and consider Option B only if the hierarchy view must
stay for large tenants.

Validation: load test with a seeded 10k/10k dataset; measure first-render time,
circuit memory, and SignalR message size before/after.

### Phase 2 — Use inline reference names; drop `NameResolver` round-trips (P1)

Precondition: the OpenAPI spec returns reference names inline. First
**regenerate the Kiota client** (`Fargo.Client/Generated/`) from the updated
spec — do not hand-edit generated files.

- Read names straight from the entity response (a user's groups, a group's
  partition rules, authorization `Sources`) and stop calling `NameResolver` for
  those references. This removes the per-GUID round-trips in
  `UserService.ResolveNamesAsync`, the audit/actor resolution, and any details
  view with many references.
- Keep `NameResolver` only for reference kinds the spec still returns without a
  name. If a batched fallback is needed there, use the `guids` list filter
  (users, groups, articles, service accounts); partitions have only `search`.
- Confirm first whether names arrive on the **reference arrays inside a detail**
  (e.g. `UserDto.UserGroups`, `Sources`) or only as each entity's own name on
  the list query — that decides how much of `NameResolver` can go.

### Phase 3 — Fix `GetGroupAsync` round-trips (P1 + P2)

- Replace the sequential parent-chain walk with a single server-computed
  resolved-authorization call for groups if available; otherwise fetch the
  ancestor chain in one `guids` batch rather than one call at a time.
- Replace `partitionService.GetAllAsync()` with the referenced partition names,
  read inline once the client is regenerated (Phase 2), or via `NameResolver`
  for only the referenced GUIDs until then.

### Phase 4 — Guard the remaining "load all" screens (P2/P3)

- Give `ServiceAccounts` the same searched/paged treatment as Articles if the
  account count can grow.
- Benchmark the `Partitions` tree at scale; if it is a problem, apply the
  Phase 1 approach (search-first with a count threshold).
- Optional: have the API/identity access response summarize very large
  partition sets instead of enumerating every GUID (P3).

---

## Guardrails to adopt (so new screens stay scalable)

- Default every list to server-side `search` + `page`/`limit`. Never
  accumulate "all pages" into memory for display.
- Resolve reference names from the entity response where the API provides them
  inline; fall back to **batched** (`guids`) resolution, never one request per
  GUID.
- Treat any full in-memory tree render as a scale risk on Blazor Server; bound
  it by count or virtualize it.
- Add a seeded large-dataset load test to CI for the Users, Articles and
  Partitions pages, asserting first-render time and payload stay within budget.

## What needs the backend team

- Regenerate the Kiota client from the OpenAPI spec that returns reference names
  inline (prerequisite for Phase 2).
- A "children of parent group" list filter, only if Phase 1 Option B is chosen.
- A `guids` filter on the partitions list endpoint (optional, only if a batched
  fallback is still needed for partitions).
- A resolved-authorization view for groups, if one does not already exist
  (Phase 3).

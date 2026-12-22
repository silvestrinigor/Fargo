# Scalability work — progress & handoff

Entry point for continuing the Fargo.Web scalability effort. Design lives in
`tasks/api_query_filters_plan.md` and `tasks/web_scalability_plan.md`.

## Landed on `develop` (in order)
1. `de334102` feat(partitions): partitions `guids` filter — **later reverted**.
2. `492231ca` chore(client): resync generated client + OpenAPI to the server
   (dropped the already-removed partition-access `Deny`). Full regens are safe now.
3. `d60a2974` feat(entities): unified bulk resolver `GET /entities/by-guids`
   (returns name/description for any kind, access-scoped) + `NameResolver`
   rebuilt on it (one batched call; **Restricted is the default** for anything
   not returned; a failed request is not cached). Reverted the per-partition
   `guids`.
4. `1729be78` feat: user/group hierarchy + membership filters —
   `rootsOnly`, `parentUserGroupGuid` (groups); `userGroupGuids`, `ungrouped` (users).
5. `b45870e4` feat: access-orphan buckets — `withoutVisibleParentGroup` (groups),
   `withoutVisibleGroup` (users).

Server filters for the lazy Users tree are **complete and tested** (Postgres,
positive + negative), client regenerated.

## Next: Slice 4 — Users lazy tree (Blazor)
Rewrite `Components/Users/UserTreePane.razor`, `Components/Pages/Users.razor`,
`Users/UserTree.cs` from eager full-load to lazy, modeled on
`Components/Items/ItemTreePane.razor`:
- Root level = four buckets: `rootsOnly` groups + `withoutVisibleParentGroup`
  groups + `ungrouped` users + `withoutVisibleGroup` users.
- Expand a group = two paged calls: child groups (`parentUserGroupGuid`) +
  members (`userGroupGuids`). A group node holds both.
- Search = flat list (like the item tree), not a tree walk.
- Open-path to the selected user/group (consider a location/ancestor endpoint;
  item tree uses `Items[guid].Location`).
- Drag/drop reparent: best-effort check on loaded nodes, API is the authority.
- Will require rewriting `tests/Fargo.Web.Tests/UserTreeTests.cs` (assumes eager).

## Then (remaining)
- Slice 5: Partitions lazy tree + its filters (`rootsOnly`,
  `withoutVisibleParentPartition`, `parentPartitionGuid`; `guids` not needed —
  resolve via `/entities/by-guids`).
- Slice 6: Items `withoutVisibleParentContainer` (+ fixes the latent orphan bug:
  a visible item under an invisible container is unreachable today).
- Slice 7: `UserService.GetGroupAsync` round-trips (parent-chain walk +
  `partitionService.GetAllAsync` per group view); remaining P1/P2 filters
  (`isActive`, article `types`, ServiceAccounts `search`/`sort`, etc.).

## How-to / gotchas
- **Regenerate the OpenAPI json without stopping the running dev API:** build in
  Release — `dotnet build src/Fargo.RestApi -c Release`. The running Debug
  instance locks Debug bins; Release writes elsewhere. The json is emitted to
  `src/Fargo.RestApi/Fargo.RestApi.json` by the `OpenApiGenerateDocuments` target.
- **Regenerate the client:** `kiota generate --openapi src/Fargo.RestApi/Fargo.RestApi.json --language CSharp --class-name FargoApiClient --namespace-name Fargo.Client --output ./src/Fargo.Client/Generated`. Never hand-edit `Generated/`.
- **Tests, lock-free:** run with `-c Release` to avoid the running Debug web/API
  locking bins. Infrastructure list tests use `PostgresFixture` (Docker);
  scope rows with a random token in the nameid + the partition filter.
- Deferred summary fields (`childGroupCount`/`memberCount`/`hasHiddenMembership`):
  not needed — chevron reveals children or "empty" on expand (item-tree precedent).
- **Verify:** that an event's actor guid resolves via `/entities/by-guids` (it
  should, `EntityType.Actor`), against real actor-history data.
- Leave the pre-existing unrelated modified files alone (SystemSettings*,
  Core/Infra actor files, PermissionTreeEditor.razor.css, SystemText.resx, etc.);
  they were already dirty before this effort and are not part of it.

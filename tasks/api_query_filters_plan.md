# API query filters plan (all entities)

Purpose: give every list endpoint the server-side filters Fargo.Web needs to
stop loading whole datasets and to drive lazy trees and pickers. Today some
screens load every row and filter in the browser (see
`tasks/web_scalability_plan.md`); that does not hold at ~10k rows on Blazor
Server. The filters below move that work to the API.

**`Items` is already the template** — it has `parentContainer`, `rootsOnly`,
`status`, `expiresBefore` on top of the common set. The goal is to bring the
other entities up to the same shape, consistently named.

All filters must be **access-aware**: the endpoint returns only rows the caller
may see, and access-dependent buckets (for example "users in no *visible*
group") are computed server-side, since the client only ever has a partial
view under lazy loading.

Confidence note: items marked *(if applicable)* depend on domain facts I have
not confirmed (e.g. whether partitions or supply orders have an active state,
whether supply orders are partition-scoped). Confirm before building.

---

## 1. Conventions to standardize across every list endpoint

These are the baseline. Where an endpoint lacks one, it is a gap (section 3).

1. **Paging + sort everywhere:** `page`, `limit`, `sort`. `sort` accepts a
   signed field (`-occurredat`, `nameid`) as the events already do.
2. **`search`** wherever a row has a human-readable name or id (nameid, name,
   client id, description).
3. **Bulk lookup by id** lives in one place, `GET /entities/by-guids`, which
   resolves any kind to its name/description (name resolution, hydrating a
   selection) — not a `guids` filter repeated on every entity path.
4. **`isActive`** (nullable bool) on every entity that has an active/inactive
   state; omit the filter to get both.
5. **Hierarchy filters** on every tree entity: `parent<Entity>Guid` (direct
   children of one node) and `rootsOnly` (top level only), mirroring the
   existing Items `parentContainer` / `rootsOnly`. "Root" must mean *no parent
   or a parent the caller cannot see*, so an orphan-by-access surfaces at the
   top instead of vanishing.
6. **`childOfAnyOfThesePartitions`** (descendant-partition scope) on every
   partition-scoped entity.
7. **Date ranges** use `periodStart` / `periodEnd` (already consistent on
   events).
8. **Array filters are plural** and repeatable (`guids`, `...Guids`), matching
   the existing `childOfAnyOfThesePartitions`.

---

## 2. Per-entity additions

### Users — `/v1/users`
Have: `childOfAnyOfThesePartitions`, `guids`, `search`, `sort`, `page`, `limit`.
Add:
- **`userGroupGuids`** (array) — **direct** members of one or more groups, paged.
  *Drives the lazy user tree: on expand, load a group's direct member users.*
  **P0.**
- **`descendantOfUserGroupGuids`** (array) — members of a group **or any of its
  subgroups**, mirroring `childOfAnyOfThesePartitions`. For "everyone under this
  branch" views and counts, since groups nest. **P1.**
- **`ungrouped`** (bool) — users in no group at all, for the "ungrouped" root
  bucket, paged. **P0.**
- **`withoutVisibleGroup`** (bool, access-scoped) — users whose every
  membership is a group the caller cannot see, for the "In groups you can't
  see" bucket. Lets the client avoid a global scan it cannot do lazily. **P1.**
- **`isActive`** (bool) — active/inactive filter. **P1.**

Required summary field: `hasHiddenMembership` (bool, access-scoped) on the user
summary — **deferred**. The lazy tree works without it (a user row can omit the
lock), the way the item tree shows a chevron for any container and reveals
"empty" on expand. Revisit only if the lock indicator is wanted.

### User groups — `/v1/user-groups`
**User groups form a hierarchy: a group can be nested inside another group.** A
tree node for a group therefore holds *both* its child groups and its member
users, so one expand is two queries — child groups here, member users via the
Users endpoint above. The tree is loaded lazily, level by level: **never fetch
the whole group set.**
Have: `childOfAnyOfThesePartitions`, `guids`, `search`, `sort`, `page`, `limit`.
Add:
- **`rootsOnly`** (bool) — **true roots only: groups with no parent**, paged.
  First query when the tree opens. **P0.**
- **`withoutVisibleParentGroup`** (bool, access-scoped) — groups that *have* a
  parent, but a parent the caller cannot see (access-orphans). The group-level
  twin of the users' `withoutVisibleGroup`; shown at the top as "groups whose
  parent you can't see" rather than faked as real roots. **P0.**
- **`parentUserGroupGuid`** — **direct** child groups of one group, paged. Drives
  each expand. **P0.**
- **`descendantOfUserGroupGuids`** (array) — a group's whole subtree, mirroring
  `childOfAnyOfThesePartitions`; for subtree search and counts. **P2.**
- **`isActive`** (bool). **P1.**

Required summary fields (`childGroupCount`, `memberCount`) — **deferred**, same
reasoning as the item tree: show an expand chevron for any group and reveal its
children or "empty" on expand, so no per-row count query is needed.

### Partitions — `/v1/partitions`
**Partitions form a hierarchy too**, with the same access-orphan case as groups:
a visible partition whose parent is a partition the caller cannot see. Loaded
lazily, level by level — never fetch the whole set.
Have: `childOfAnyOfThesePartitions`, `search`, `sort`, `page`, `limit`.
Add:
- **No per-entity `guids`.** Bulk lookup by id is centralized in
  `/entities/by-guids` (see below), not scattered on each entity path. (The
  partitions `guids` filter added earlier was reverted for this.)
- **`rootsOnly`** (bool) — **true roots only: partitions with no parent**, paged.
  First query when the tree opens. **P0.**
- **`withoutVisibleParentPartition`** (bool, access-scoped) — partitions with a
  parent the caller cannot see (access-orphans); the twin of the groups'
  `withoutVisibleParentGroup`, shown at the top rather than faked as roots. **P0.**
- **`parentPartitionGuid`** — **direct** child partitions of one partition,
  paged; drives each expand. **P0.**
- **`isActive`** (bool) *(if applicable)*. **P2.**

Required summary field: `childPartitionCount` (access-scoped) on the partition
summary, so the UI knows whether to draw an expand chevron without a probe.

### Articles — `/v1/articles`
Have: `childOfAnyOfThesePartitions`, `guids`, `search`, `sort`, `page`, `limit`.
Add:
- **`isActive`** (bool) — pickers already need "active only" (ArticlePicker
  skips inactive); do it server-side instead of filtering a page client-side.
  **P1.**
- **`types`** (array of article type) — filter by Default / Variation / Pack /
  Kit / Container, for pickers that only accept one kind (e.g. containers).
  **P1.**

### Items — `/v1/items`
Have: `childOfAnyOfThesePartitions`, `guids`, `search`, `sort`, `page`, `limit`,
`parentContainer`, `rootsOnly`, `status`, `expiresBefore`.
Add:
- **`articleGuids`** (array) — items of a given article, paged. **P2.**
- (template is otherwise complete.)

### Service accounts — `/v1/service-accounts`
Have: `guids`, `page`, `limit` only — the thinnest endpoint.
Add:
- **`search`** (client id / name). **P1.**
- **`sort`**. **P1.**
- **`isActive`** (bool). **P1.**
- **`childOfAnyOfThesePartitions`** — consistency with other partition-scoped
  entities. **P2.**

### Supply orders — `/v1/supply-orders`
Have: `guids`, `search`, `status`, `page`, `limit`.
Add:
- **`sort`**. **P1.**
- **`periodStart` / `periodEnd`** — by created/placed date. **P2.**
- **`childOfAnyOfThesePartitions`** *(if partition-scoped)*. **P2.**

### Entities (partition contents + by-id resolve) — `/v1/entities`
Have: `partitionGuid`, `types`, `search`, `sort`, `page`, `limit`.
Add:
- **`GET /entities/by-guids`** **DONE** — the unified bulk resolver: pass any
  mix of entity ids and get back each one's kind, name, description and
  partitions, access-scoped; ids the caller cannot access are left out
  (→ restricted on the client). This is the one place bulk-by-id lives, so the
  per-entity list endpoints stay focused on their own filters. Backs the web
  `NameResolver`.
- **`includeDescendents`** (bool) — include entities in descendant partitions,
  matching the inventory endpoint's flag. **P2.**

### Event endpoints — `*/…events`
Have (vary): `actorGuid`, `eventType`, `periodStart/End`, `sort`, `page`,
`limit`, entity guid; `correlationGuid` only on item/stock.
Add, for consistency:
- **`correlationGuid`** on user, user-group, partition and service-account
  events, so related events can be traced like item/stock events. **P2.**
- Make **`eventType`** repeatable (array) everywhere, to filter several types
  in one request. **P2.**

---

## 3. Cross-cutting consistency gaps (quick wins)

- **Bulk lookup by id** is centralized in `GET /entities/by-guids` (DONE), not
  a `guids` filter per entity. (done)
- **`search`** missing on **ServiceAccounts**. (P1)
- **`sort`** missing on **ServiceAccounts** and **SupplyOrders**. (P1)
- **`isActive`** missing on **Users, UserGroups, Articles, ServiceAccounts**
  (and Partitions/Items if they have the state). (P1)
- **Hierarchy filters** (`rootsOnly`, `parent…Guid`, `withoutVisibleParent…`)
  exist only as `parentContainer`/`rootsOnly` on **Items**; missing on
  **UserGroups** and **Partitions**, which both nest and need the full lazy set.
  (P0)
- **`childOfAnyOfThesePartitions`** missing on **ServiceAccounts** and
  **SupplyOrders**. (P2)

---

## 4. Priority summary

**P0 — unblocks the Users lazy tree and batch name resolution**
- Users: `userGroupGuids`, `ungrouped`, `withoutVisibleGroup` — **DONE**
  (summary `hasHiddenMembership` deferred).
- UserGroups: `rootsOnly`, `parentUserGroupGuid`, `withoutVisibleParentGroup` —
  **DONE** (summary `childGroupCount` / `memberCount` deferred).
- Partitions: `guids`, `rootsOnly`, `withoutVisibleParentPartition`,
  `parentPartitionGuid` (and `childPartitionCount` deferred).

**P1 — removes remaining client-side filtering / full loads**
- Users: `descendantOfUserGroupGuids`, `isActive`.
- UserGroups: `isActive`.
- Articles: `isActive`, `types`.
- ServiceAccounts: `search`, `sort`, `isActive`.
- SupplyOrders: `sort`.

**P2 — consistency and nice-to-have**
- Items `articleGuids`; ServiceAccounts/SupplyOrders `childOfAnyOfThesePartitions`;
  SupplyOrders date range; Entities `includeDescendents`; event
  `correlationGuid` + repeatable `eventType`; Partitions `isActive`.

---

## 5. Notes for the API team

- **Client drift resynced.** The generated client and OpenAPI json were stale
  versus the server (partition-access `Deny`, removed by migration
  `RemovePartitionAccessDeny`, still lingered in `PartitionAccessRuleDto` /
  `PartitionAccessChange`). Resynced by regeneration; no consumer code changed,
  since web/CLI/MCP never read that field. Full regens are safe again.
- Every filter is **access-scoped**; never leak rows the caller cannot read,
  and compute access-dependent buckets (`ungrouped`, `withoutVisibleGroup`,
  "root = no visible parent") on the server.
- After the spec changes, **regenerate the Kiota client**
  (`Fargo.Client/Generated/`) — the web app cannot use a filter the generated
  builders do not expose, and those files are not hand-edited.
- Keep names and shapes identical to the existing Items filters so the client
  code stays uniform.

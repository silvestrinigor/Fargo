# Entities bar content plan (Fargo.Web)

Purpose: add a new navigation-rail entry, **Entities**, that queries entities
of every kind through one filter form. Clicking it opens filter options in the
left pane (where other sections show their tree), and the result is a paginated
list of entities in the right pane (where other sections show entity details).

This is a query/explorer screen, not a master–detail editor: there is no single
"selected entity" to edit here. Each result row links to that entity's own page
(`/articles/{guid}`, `/items/{guid}`, etc.), which is where editing happens.

---

## 1. What already exists (reuse, do not rebuild)

- **The two-pane "bar content" shape** is `.fargo-layout` in `wwwroot/app.css`
  (`app.css` lines ~405): `.fargo-layout-list` (left) and
  `.fargo-layout-details` (right). Every section page (`Partitions.razor`,
  `Articles.razor`, `Items.razor`) uses it. The new page uses the same shape:
  filters in `.fargo-layout-list`, results in `.fargo-layout-details`.
- **The nav entry pattern** is `Components/Layout/NavMenu.razor`: a
  `FluentNavLink` gated by a `UserAccessService` flag, with a
  `RegularIcons.Size20.*` icon.
- **The cross-kind entity endpoint already exists.** The generated client
  `V1.Entities.GetAsync` (`/v1/entities`) returns `PagedResultOfPartitionEntityDto`
  and accepts these query parameters:
  `partitionGuid` (single, nullable `Guid?`), `types` (`int?[]`),
  `search`, `sort`, `page`, `limit`. The `types` array is the entity-type
  filter the request asks for; no API change is needed for it.
- **The hydration service already exists.** `Partitions/PartitionEntitiesService`
  takes a page of `(guid, type)` from `/v1/entities` and reads each kind's
  details from its own list endpoint in parallel, returning `PartitionEntityRow`
  rows (`Partitions/PartitionModels.cs`: `PartitionEntityRow`,
  `PartitionEntityKind`, `PartitionEntityPage`). It is access-aware (skips lists
  the user cannot read) and already resolves item → article names and icons.
- **The row rendering already exists.** `Partitions/PartitionEntityList.razor`
  renders those rows: icon per kind, title with link or restricted label,
  kind label, inactive/status badges, a count, and a "Load more" button
  (page-by-page). This is exactly the "paginated list of entities" the request
  describes.
- **Picker building blocks:** `Shared/PartitionPicker`, `Partitions/PartitionTree`
  and `Partitions/PartitionTreePane` for choosing a partition; `ArticleTypeIcon`
  for icons; `Common/NameResolver` for names.

The gap is small: today `PartitionEntitiesService.ListAsync` always sends one
`partitionGuid` and never sends `types`. The new screen needs to query with an
**optional** partition and an **optional set of types**, driven by a filter form.

---

## 2. Decisions (confirmed) and API change

1. **No partition = all visible partitions.** `/v1/entities` is changed so the
   partition filter is optional: omitting it lists every entity the caller can
   see, access-filtered and paged, exactly like the Articles/Items lists.
2. **Multiple partitions.** The endpoint is changed to accept a
   `partitionGuids` array (replacing the single required `partitionGuid`), so
   the filter can name more than one partition. Empty/absent = all. This reuses
   the established `PartitionQueryFilter.ForPartitionedEntities` pattern already
   used by `ArticlesQuery`, and the entity repository already filters by a
   collection of partitions internally, so the change is small:
   - `PartitionEntitiesQuery`: `Guid PartitionGuid` → `IReadOnlyCollection<Guid>? PartitionGuids`.
   - handler: drop the single-partition access check; compute the allowed set
     with `PartitionQueryFilter.ForPartitionedEntities(actor.PartitionAccessGuids, query.PartitionGuids)`
     and return an empty page (not 404) when the caller can see none.
   - `IPartitionEntityQueryRepository.GetManyInfoAsync`: `Guid partitionGuid` →
     `IReadOnlyCollection<Guid> partitionGuids` (the impl already wraps a single
     guid into a collection; just use the parameter).
   - `EntityEndpoints.GetEntities`: `Guid partitionGuid` → `Guid[]? partitionGuids`.
   - regenerate the Kiota client (`scripts/generate-http-client.sh`: build
     RestApi to emit `Fargo.RestApi.json`, then `kiota generate`).
   The partition Entities topic (`PartitionEntityList`) keeps the same behavior
   by passing a one-element array.
3. **Does a partition filter include descendants?** The partition Entities topic
   lists only entities placed *directly* in the partition. Confirm whether this
   screen should do the same or include the subtree; if subtree is wanted, that
   is an API capability to confirm, not a browser-side expansion.
4. **Which `types` numbers are valid?** `PartitionEntitiesService` already maps
   Article=0, Item=1, Actor=2, UserGroup=3, SupplyOrder=5. Confirm the full set
   and whether "Actor" (2) must be offered as one type or split into User /
   Service account in the UI (the list splits actors into both when hydrating).

---

## 3. Target behavior

- Route `/entities`, default layout (`MainLayout`), `[Authorize]`. Nav entry
  "Entities" shown when the user may read at least one entity kind.
- **Left pane — filter form** (same slot as the tree):
  - **Entity types**: a multi-select of the kinds the user may read (checkbox
    list or `FluentSelect` multiple). Empty = all kinds. Maps to `types`.
  - **Partition**: a single-partition picker with an "All partitions" default.
    Maps to `partitionGuid` (omitted when "All").
  - **Search**: text, maps to `search` (debounced, as in `PartitionEntityList`).
  - An "Apply" affordance is not required if filters query live; follow the
    `PartitionEntityList` live-search pattern (300 ms debounce) and re-query on
    any filter change. Reset button clears all filters.
- **Right pane — results** (same slot as details): the paginated entity list,
  the count line, loading / empty / error states, and "Load more". Each row
  links to the entity's page when one exists; restricted rows show a lock and a
  muted label, never a GUID or a link (per the skill's "Showing related
  entities" rules).
- States: before any query, show a neutral "choose filters" empty state; while
  loading, a progress ring; on error, a `StatusMessage` error; empty result,
  a muted "no entities match" message.

---

## 4. Components and files to add

```
Components/Pages/Entities.razor                     # route, two-pane layout, owns filter state + results
Components/Pages/Entities.razor.css                 # page-only styles (filter form spacing)
Components/Entities/EntityFilterForm.razor          # left pane: types + partition + search + reset
Components/Entities/EntityResultList.razor          # right pane: paginated rows (generalized PartitionEntityList)
Components/Entities/EntityHelp.cs                    # HelpTopic texts for the screen and its sections
Resources/EntitiesText.resx (+ ResourceTypes.cs marker EntitiesText)
```

Decisions:
- **Generalize, don't duplicate the list.** Extract the row-rendering of
  `PartitionEntityList.razor` into `EntityResultList` that takes a query
  delegate `Func<EntityQuery, int page, CancellationToken, Task<PartitionEntityPage>>`
  (or an injected query service) instead of a hard-coded `PartitionGuid`. Then
  `PartitionEntityList` can either keep its own copy or call the shared list
  with a partition-only query. Prefer one shared list to avoid drift; keep the
  change to `PartitionEntityList` minimal and behavior-identical.
- **One query service.** Either (a) widen `PartitionEntitiesService.ListAsync`
  to accept optional `partitionGuid` and `IReadOnlyList<int>? types`, or
  (b) add a sibling `EntityQueryService` that calls `V1.Entities` with the full
  filter set and reuses the same hydration helpers. (a) is less code and keeps
  the hydration in one place; rename the type later if "Partition" in the name
  becomes misleading. Pick (a) unless the partition topic needs to stay frozen.
- **Filter model**: a small `EntityQuery` record
  (`Guid? PartitionGuid`, `IReadOnlyList<int> Types`, `string? Search`) owned by
  `Entities.razor`; the page re-queries on change and keeps the filters in the
  URL query string so a filtered view is linkable
  (`/entities?types=0,1&partition={guid}&q=...`), mirroring how `Partitions`
  keeps the selection in the route.

---

## 5. Data layer changes

- Widen `PartitionEntitiesService.ListAsync` (or new `EntityQueryService`):
  - `partitionGuid` becomes `Guid?`; send it only when set.
  - add `IReadOnlyList<int>? types`; send as `request.QueryParameters.Types`
    when non-empty.
  - keep the existing access-aware hydration (`DetailsAsync`) unchanged.
- Register the service in `Program.cs` as scoped if a new one is added
  (alongside `PartitionEntitiesService`).
- Access: read `UserAccess` once on the page; build the offered type list from
  the `CanRead*` flags so the user is never offered a kind they cannot read
  (the API still enforces it).

---

## 6. Localization (required)

- Add `EntitiesText` marker to `Resources/ResourceTypes.cs` and
  `Resources/EntitiesText.resx`. Keys `Entities_*` (`Area_Element_Meaning`).
  Reuse `ReferenceText` for restricted labels and the existing
  `Entities_Kind_*` keys if they are moved to a shared resource; otherwise add
  kind labels here. Count/plurals via `L.Plural(..., "Entities_Count")`.
- Help texts as `HelpTopic.Localized<EntitiesText>(...)` for the page and the
  filter sections, in line with `docs/concepts`.
- Nav label `Nav_Entities` in `LayoutText.resx`.

---

## 7. Navigation and permissions

- `NavMenu.razor`: add a gated `FluentNavLink Href="/entities"` with an icon
  (e.g. `RegularIcons.Size20.Search` or `AppsList` — confirm the icon exists in
  the package before using it). Gate on
  `access.CanReadArticles || CanReadItems || CanReadUsers || CanReadUserGroups
  || CanReadServiceAccounts || CanReadSupplyOrders` (whichever `UserAccess`
  exposes).
- No create action on this screen; creation stays in the global "New" menu.

---

## 8. Design system (grayscale) checklist for this screen

- Two-pane `.fargo-layout`; filter form uses `FluentStack` with 4px-multiple
  gaps, `FluentSelect`/`FluentCheckbox` for types, `PartitionPicker` for the
  partition, `FluentSearch` for text. No fixed widths (localization headroom).
- Icons monochrome (`Color.Custom`/`currentColor` as the existing list does);
  no `Color.Accent`. Reuse `ArticleTypeIcon` and the kind icons from
  `PartitionEntityList`.
- Loading / empty / error states explicit. Restricted rows per the reference
  rules. Visible focus on every control.

---

## 9. Phased tasks

1. **Confirm open questions (section 2)** with the API — especially whether
   `partitionGuid` is optional. Blocks the "All partitions" option.
2. **Data:** widen `PartitionEntitiesService.ListAsync` for optional partition
   and `types`; unit-coverage for the new argument handling if a test project
   covers the web services.
3. **Shared list:** extract `EntityResultList` from `PartitionEntityList`
   (behavior-identical) and point the partition topic at it.
4. **Filter form:** `EntityFilterForm` (types, partition, search, reset),
   access-aware option list.
5. **Page:** `Entities.razor` wiring the two panes, URL-query filter state,
   re-query on change, states, help.
6. **Nav + i18n:** `Nav_Entities`, `EntitiesText.resx`, marker type, help texts.
7. **Verify:** build clean (no new warnings), grayscale scan, light/dark test,
   states, restricted rows, pagination, deep-link via query string.

---

## 10. Status and follow-ups

Implemented: the API change (optional, multi-valued `partitionGuids` plus
`types` on `/v1/entities`), the regenerated client, the widened
`PartitionEntitiesService.ListAsync`, the generalized `PartitionEntityList`,
and the `/entities` page with its filter form and nav entry.

Out of scope (follow-ups):

- URL-query filter state so a filtered view is linkable (the page keeps the
  filters in memory only for now).
- Subtree inclusion if the API cannot do it server-side.
- Additional filters (active/inactive, date ranges, per-kind fields). These
  belong with the per-endpoint work in `tasks/api_query_filters_plan.md`.
- Bulk actions on results; this screen is read/navigate only.
- Separating "Users" from "Service accounts" in the type filter: both are the
  API's Actor kind, so the types filter cannot tell them apart.

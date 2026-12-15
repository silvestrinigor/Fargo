# Plan: Articles page in Fargo.Web

## Implementation status (done)

Implemented with these changes to the plan below, decided during review:

- The list is a plain vertical list of article names in the order the API
  returns. It is not sorted by the web app and not grouped by initial letter.
- `GET /v1/identity/access` was added to the API. It returns the caller's
  permissions and accessible partitions, and the nav shows "Articles" only
  with `ReadArticle`.
- Per-user API access (step 0) is `UserFargoClients`, `CurrentUserApi` and
  `SessionTokenStore`. Each session sends and refreshes its own tokens.
- The app uses global interactive routing, so selecting an article only
  changes the page parameter and the list is not rebuilt.
- Details, stock and the names of referenced articles and partitions load in
  parallel and each section shows as soon as its data arrives
  (`Common/NameResolver`).
- Tests are plain xUnit in `tests/Fargo.Web.Tests`. bUnit was not added.
## Goal

One page, `/articles`, with a master-detail layout so the user never leaves it:

```
+--------------+----------------------+--------------------------------+
| Nav rail     | Articles list        | Article details                |
|  Home        |  [ search ........ ] |  Name, ids, type, tracking,    |
|  Articles *  |  A                   |  dimensions, mass, shelf life, |
|              |   Anvil              |  partitions, inventory,        |
|              |   Axle      <- click |  kit / pack / variation data   |
|              |  B                   |                                |
|              |   Bolt               |                                |
+--------------+----------------------+--------------------------------+
```

- Clicking **Articles** in the nav opens the list pane on the right of the nav.
- The list is **separated by article name**: sorted by name (`sort=name`) and
  split under an alphabetical group header (A, B, C, ...; `#` for names that
  start with a digit or symbol).
- A search box filters the list by query.
- Clicking an article opens its details in a pane to the right of the list.
  Clicking another article swaps the details; the list, scroll position and
  search text stay as they are.

## Decisions to confirm

1. **"Separated by article name"** is read as grouping by first letter of the
   name. If a different split is meant (one row per distinct name, grouping by
   type, etc.), only step 4 changes.
2. **Selection in the URL:** `/articles` and `/articles/{guid}`. Both routes are
   served by the same page component, so the panes are not re-created when the
   selection changes, and a details view can be bookmarked or refreshed.
3. **Read only** in this increment. Create, edit, delete and inventory
   movements are separate follow-ups.
4. **Search is server side** (`search` query parameter of `GET /v1/articles`)
   and debounced, not filtered in memory, because the list is paged.

## API surface already available (Fargo.Client, Kiota)

- List: `GET /v1/articles?search&sort&page&limit&childOfAnyOfThesePartitions`
  returns `PagedResultOfArticleSummaryDto` (`Items`, `Page`, `Limit`,
  `TotalCount`, `TotalPages`, `HasNextPage`, `HasPreviousPage`).
  `ArticleSummaryDto`: `Guid`, `Name`, `Description`, `ExternalId`, `Color`,
  `ArticleType`, `TrackingMode`, `IsActive`, `UnitValueScore`.
- Details: `GET /v1/articles/{guid}` returns `ArticleDto` (summary fields plus
  `Dimension`, `Mass`, `ShelfLife`, `Partitions`, `Container`, `Pack`,
  `Variation`, `KitComponents`).
- Inventory: `GET /v1/articles/{guid}/inventory` returns `ArticleInventoryDto`
  (`Active`, `Lost`, `ActiveMass`, `ActiveVolume`, ...).
- Enums come as numbers. `ArticleType`: 1 Default, 2 Variation, 3 Pack, 4 Kit,
  5 Container. `TrackingMode`: 1 Entity, 2 Event. The page maps them to labels
  in one place.

## Step 0: authenticated data calls (blocking prerequisite)

`tasks/fargo_web_plan.md` lists this as the open follow-up: the Fargo client is
registered with its process-wide singleton token store, which is right for the
anonymous login call but wrong for per-user requests. The Articles page is the
first feature that needs user-scoped data, so this must land first.

- Resolve the API client per Blazor circuit/user, with the access token taken
  from `TokenSessionStore` (keyed by the auth cookie session id) and refreshed
  through the existing refresh flow.
- Never share one user's tokens with another circuit. Add a test that two
  scopes with different users send different `Authorization` headers.
- Map API errors: `401` after a failed refresh redirects to
  `/login?error=expired` (the page already handles that value); `403` shows a
  "no permission" state; other `FargoApiException`s show a message bar.

Deliverable: a scoped service (for example `ArticleService` in
`Fargo.Web/Articles/`) that wraps the client calls and hides Kiota types from
the components.

## Step 1: data layer (`src/Fargo.Web/Articles/`)

- `ArticleService` with `SearchAsync(string? search, int page, int limit, ct)`
  (always `sort=name`), `GetAsync(Guid, ct)`, `GetInventoryAsync(Guid, ct)`.
- Small view models (`ArticleListItem`, `ArticleDetails`) built from the DTOs,
  so nullable generated types and the numeric enums stop at this boundary.
- `ArticleLabels` static class: `ArticleType` and `TrackingMode` to display text.
- `ArticleGrouping.GroupByInitial(IEnumerable<ArticleListItem>)`: pure function
  returning ordered `(string Initial, IReadOnlyList<ArticleListItem>)` groups;
  case and accent insensitive, `#` for non-letters.

## Step 2: page shell

- `Components/Pages/Articles.razor` with `@page "/articles"` and
  `@page "/articles/{Guid:guid?}"`, `@rendermode InteractiveServer`,
  `[Authorize]`.
- Two-pane layout in `Articles.razor.css`: the list pane is a fixed width
  (about 320px) with its own scroll; the details pane takes the remaining
  space with its own scroll. Both use the grayscale tokens (`--fargo-surface`,
  `--fargo-border`), and the selected row uses the inverse tokens.
- Nav: add `FluentNavLink Href="/articles"` with `RegularIcons.Size20.Box` (or
  the closest existing icon; confirm the name compiles) to `NavMenu.razor`.
  `Match="NavLinkMatch.Prefix"` so it stays active on `/articles/{guid}`.
- Selecting an article calls `Navigation.NavigateTo($"/articles/{guid}")`.
  Because the same component handles both routes, only `OnParametersSetAsync`
  runs and the list pane is untouched.

## Step 3: components (`Components/Articles/`)

- `ArticleListPane.razor`: `FluentSearch` (debounced about 300 ms) on top, the
  grouped list below, and paging.
- `ArticleDetailsPane.razor`: header with name and an active/inactive label,
  then sections: Identification (external id, type, tracking mode), Physical
  (dimension, mass, shelf life), Stock (inventory numbers), Composition (kit
  components, pack, variation, container, shown only when the type applies),
  Partitions.
- Both are presentational: they receive data and raise `EventCallback`s. Only
  `Articles.razor` talks to `ArticleService`.

## Step 4: list behaviour

- Initial load: first page, `limit=50`, `sort=name`.
- Paging: "Load more" button at the bottom while `HasNextPage`; appended pages
  are merged into the same groups. This keeps the alphabetical headers
  continuous, which numbered pages would break. If the API turns out to be
  slow for large catalogs, switch to `Virtualize`.
- Search: each change resets to page 1 and cancels the in-flight request
  (`CancellationTokenSource`) so a slow earlier result cannot overwrite a newer
  one. Show the result count (`TotalCount`).
- Selected row stays highlighted when the search changes, even if it is no
  longer in the results; the details pane is not cleared by a search.

## Step 5: details behaviour

- Load `ArticleDto` and inventory in parallel; the pane shows a skeleton while
  loading. Inventory failing must not hide the rest of the details: show an
  inline message in the Stock section only.
- `404` for an unknown guid shows "Article not found" in the pane.
- Empty state when no article is selected: "Select an article to see its
  details."
- A request for a previous selection that finishes late is discarded.

## Step 6: states and accessibility

- Every pane has loading, empty, and error states, with text and icon (no
  color-only meaning, per the grayscale design rules in the `fargo-web` skill).
- The list is a `role="listbox"` (or a list of buttons) with arrow-key
  navigation and visible focus; the selected row has `aria-selected` /
  `aria-current`.
- On narrow screens (under about 900px) the panes stack: list first, details
  replace it when an article is open, with a Back button.

## Step 7: tests

- `Fargo.Web.Tests` (new, xUnit + bUnit; the project does not exist yet and was
  already listed as a follow-up):
  - `ArticleGrouping`: order, case/accent folding, `#` bucket, empty input.
  - `ArticleLabels`: every enum value maps; unknown values do not throw.
  - `ArticleListPane`: renders groups, search raises the callback after the
    debounce, "Load more" only while `HasNextPage`.
  - `ArticleDetailsPane`: empty, loading, not found, and a full article;
    composition sections appear only for the matching type.
  - Step 0: per-user token isolation test.
- Manual check with the AppHost running: search, switching articles without the
  list reloading, refresh on `/articles/{guid}`, expired session redirect,
  light and dark behavior of the grayscale tokens.

## Step 8: docs and delivery

- Add the page to `docs/` where the Web front end is described, if such a page
  exists; otherwise note it in `tasks/fargo_web_plan.md`.
- Commits (Conventional Commits, one logical change each):
  1. `feat(web): send per-user tokens on API requests` (step 0)
  2. `feat(web): add article service and view models` (step 1)
  3. `feat(web): add articles page with search and details` (steps 2 to 6)
  4. `test(web): cover articles grouping and panes` (step 7)
- Update the `fargo-web` skill if the page introduces a reusable pattern
  (for example the master-detail layout classes).

## Risks

- **Step 0 is the largest unknown.** Scoped token handling with refresh inside
  a Blazor circuit is easy to get subtly wrong (shared state, refresh races).
  Do it first and in isolation.
- Fluent v4 `FluentSearch` and `FluentDataGrid` behave differently from v3
  examples online; check the v4.14 docs before using a parameter.
- Permissions: the user may lack the article read permission; the `403` state
  has to be real, not an afterthought.
- The summary DTO has no inventory, so the list shows no stock numbers. Adding
  them would be one request per row, which is not planned.

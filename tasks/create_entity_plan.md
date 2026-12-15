# Plan: "New" button to create entities, starting with articles

## Implementation status (default articles done)

Decisions: "New" opens a large create dialog with the entity options (it
first opened a menu and a form on `/articles/new`; changed after review); only the Default type for now; the color is picked with the
browser color selector or typed as `#RRGGBB`.

Done: the "New" button and menu (icon only when the rail is collapsed), the
`CreateOptions` registry, the default article form with General (including
color and tracking mode), Partitions and Physical topics, information texts,
the color shown in the article view, and the shared `PartitionPicker` and
`ServerValidation` now used by the edit form too. Verified against the running
API: creating an article with every field and a rejected mass (400).

Update: all five types are created from the same article form (type chosen at the
top), with `ArticlePicker` for sources, components and allowed articles. The color
is no longer asked at creation; it is set by editing. Verified against the
running API for every type.
## Goal

A button at the bottom left of the navigation rail opens a menu of the
entities the user can create. Today the menu holds only "Article". Later
entities (items, partitions, users, ...) are added to the menu without
changing the button.

## Decisions to confirm

1. **Where the article form opens.** Recommended: in the details pane of the
   Articles page, on the route `/articles/new`. This is the same in-place
   pattern as editing, so the list and its search stay on screen. After the
   create, the page moves to `/articles/{guid}` and shows the new article.
   The alternative is a dialog. A dialog would work on any page, but it is
   cramped for kits and containers, which need article pickers.
2. **Menu even with one option.** Recommended: yes. "New" always opens a menu,
   even with only "Article" in it, so the behavior does not change when more
   entities arrive. The alternative is to go straight to the article form
   while it is the only option.
3. **Article types in this increment.** Recommended: all five, as one form
   that changes with the type: Default, Variation, Pack, Kit, Container. The
   alternative is Default first and the other types later.
4. **Color.** The API accepts a color (`#RRGGBB`) at create. Recommended: a
   plain text field with no swatch, so the UI stays grayscale. The color is
   article data, not UI. The alternative is to leave color out of the form.

## The button and the menu

- `NavMenu.razor` becomes a column: the `FluentNavMenu` on top and a footer
  at the bottom, kept above the page footer.
- The footer holds one `FluentButton`, "New", with the `Add` icon.
  - It opens a `FluentMenu` anchored to the button, opening upward.
  - When the nav rail is collapsed, it shows only the icon, with a title and
    an `aria-label`.
- The menu items come from a small registry, `Common/CreateOptions.cs`. Each
  option has:
  - a label;
  - an icon;
  - a required permission;
  - a target route.

  Today there is one option:
  `Article`, `Box` icon, `CreateArticle` (1), `/articles/new`.
- The button shows only the options the user has the permission for, read
  from `UserAccess`. When there are none, the button is hidden. The API still
  enforces the permissions.
- Adding a future entity means adding a registry entry and its page or form.
  The button and the menu do not change.

## The article create form

### Page and route

- `Articles.razor` gains `@page "/articles/new"`.
  - The details pane shows `ArticleCreateForm` instead of the details or
    the edit form.
  - The list stays, with no row selected.
- Without `CreateArticle` the pane shows "You do not have permission to
  create articles."
- Leaving with unsaved input asks first, with the same `NavigationLock`
  dialog as the edit form.

### Type first

The form opens with a choice of type: Default, Variation, Pack, Kit or
Container.

- Each type appears with its `ArticleTypeIcon`, one line of explanation and
  an information button.
- The type decides which fields show and which endpoint is called. Changing
  the type keeps the shared fields (name, description and so on).

### Topics

The topics are the same as the edit form, plus Composition for the types that
need it.

| Topic | Fields |
|---|---|
| General | Name (required), description, external id, unit value score, color, and tracking mode for Default only (Entity or Event; the others inherit it, and containers are always Entity). |
| Composition | Depends on the type (see below). Hidden for Default. |
| Physical | Mass, lengths X/Y/Z, shelf life in days. |
| Partitions | Optional. Empty means the API puts the article in the creator's own partitions. The information text explains this. Adding needs `ReadPartition` and offers only accessible partitions, as in the edit form. |

Composition by type, matching the API contract:

- **Variation:** the source article (`fromArticleGuid`, required).
- **Pack:** the source article and the quantity per pack (required, greater
  than 0).
- **Kit:** components, at least one, each an article and a quantity. All
  components must share one tracking mode; the form checks this from the
  picked articles before sending.
- **Container:**
  - Max mass and max volume, both optional. Volume units are `mm3`, `cm3`,
    `m3`, `in3` and `ft3`.
  - Allowed articles, optional, each with an optional max quantity.
  - A max quantity is allowed only for an entity-tracked article.

### Article picker

`Components/Articles/ArticlePicker.razor` is a reusable component:

- It searches articles through the existing list search and shows results
  with `ArticleTypeIcon`.
- It returns a `NamedReference` plus the article's tracking mode.
- It leaves out inactive articles, because the API refuses them as sources,
  components and allowed articles. It also leaves out articles already
  picked.

### Save

- The create is one request to the endpoint of the chosen type:
  `POST /v1/articles`, `/variation`, `/pack`, `/kit` or `/container`. This
  keeps the "one request per save" rule.
- Only filled fields are sent. Empty optional fields are left out.
- While the request runs, the Create button is disabled. These endpoints take
  no idempotency key, so a double click must not create two articles.
- On success:
  - Insert the new row into the list: refresh the first page of the list so
    the API order is kept.
  - Navigate to `/articles/{guid}` and show "Article created."
- On failure:
  - Show validation errors (400/422) on their field when the error names one,
    and at the top otherwise, like the edit form.
  - `403` covers both "no permission" and "no partition to put it in". The
    API reports the second as access denied, so the message names both
    causes.

## Code

- `Articles/ArticleCreateModel.cs`:
  - The type, the shared fields and the type-specific fields.
  - `DataAnnotations` that match the API limits, reusing `MeasureAttribute`.
    `MeasureKind.Volume` is added for container volume.
  - A `Validate` step for the cross-field rules: kit has at least one
    component, components share a tracking mode, a max quantity only for an
    entity-tracked article, pack quantity greater than 0.
- `Articles/ArticleCreateRequestBuilder.cs`, pure and unit tested: turns the
  model into the matching DTO (`ArticleCreateDto`, `ArticleCreateVariationDto`,
  `ArticleCreatePackDto`, `ArticleCreateKitDto`, `ArticleCreateContainerDto`).
- `ArticleService.CreateAsync(model)` returns the new GUID.
- `FargoPermissions.CreateArticle = 1` and `UserAccess.CanCreateArticles`.
- `Common/CreateOptions.cs`, the registry, and
  `Components/Layout/CreateMenu.razor`, the button and the menu.
- `ArticleHelp` gains texts for:
  - Creating an article, including the default partitions.
  - Each type.
  - Composition while creating.
- The `fargo-web` skill gains the "New" menu pattern: the registry, the
  permission filter, and creating in place on `/{entity}/new`.

## Tests (`tests/Fargo.Web.Tests`)

- `ArticleCreateRequestBuilder`, per type:
  - The right DTO and fields.
  - Empty optional fields are left out.
  - Shelf life in days is written in the API format.
  - Partitions are sent only when chosen.
- Cross-field validation:
  - A kit without components fails.
  - Mixed tracking modes fail.
  - A max quantity on an event-tracked allowed article fails.
  - A pack quantity of 0 fails.
- `ArticleService.CreateAsync`, with the fake HTTP handler:
  - The right endpoint per type.
  - The GUID is read from the response.
  - `403` and `400` surface as typed exceptions.
- `CreateOptions`: only the options the user has the permission for, and none
  without permissions.
- Measures: the volume units.
- Manual check with the AppHost running:
  - Create one article of each type.
  - Create without partitions and check where it lands.
  - Sign in as a user without `CreateArticle`: the button is hidden.
  - Collapse the nav rail.
  - Leave the form with unsaved input.

## Risks

- **Kit tracking check.** The form checks the components from the picked
  articles. If an article changes meanwhile, the API still refuses the
  request, and its message is shown.
- **Fluent v4 `FluentMenu`.** It must be anchored to a button in a collapsible
  nav rail and open upward near the bottom of the screen. Check the v4.14
  parameters (`Anchor`, `VerticalPosition`) before building.
- **No idempotency key on create.** A network retry by the resilience handler
  after the server already created the article would create a second one.
  This is rare, and the same as in the CLI today. The API would need to accept
  keys on create to rule it out.

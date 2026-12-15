# Plan: edit an article on the Articles page

## Implementation status (done)

Implemented as planned, with the decisions confirmed: the form is in the
details pane; color, type, tracking and composition stay read-only; shelf life
is entered in days; last write wins for now (the API has a concurrency control
that can be used later).

Differences from the plan:

- No rule that an article keeps at least one partition: the view already
  allows articles without partitions, so the form does not enforce it.
- The save confirmation is an inline `StatusMessage` instead of a Fluent toast,
  whose icons are colored.
- Verified against the running API: changing and clearing every field, the
  active state, restoring the values, and a rejected mass (400, shown at the
  top of the form because the API names no field in it).
## Goal

From the details pane of `/articles/{guid}`, the user edits the selected
article without leaving the page. The list, its search and its scroll position
stay as they are. After a save, the details and the list row show the new
values.

## Decisions to confirm

1. **Where the form opens.** Recommended: in the details pane itself. An
   "Edit" button switches the pane from view to form; "Save" and "Cancel"
   switch it back. The alternatives are a dialog (`IDialogService`) or a
   separate `/articles/{guid}/edit` route. Both break the single-page flow the
   page was built around.
2. **What is editable.** The edit is limited to what the API can change:
   - `PATCH /v1/articles/{guid}`: name, description, external id, mass,
     dimension (X, Y, Z), shelf life, unit value score.
   - `PUT /v1/articles/{guid}/is-active`: active or inactive.
   - `PUT /v1/articles/{guid}/partitions`: add and remove partitions.

   The API has no update for color, tracking mode, type, pack source and
   quantity, kit components, variation source, or container limits and
   allowed articles. They stay read-only in this increment. Changing them is
   an API change first, and a separate task.
3. **Shelf life input.** The API takes a `TimeSpan` (`d.hh:mm:ss`). The form
   asks for a number of days.
4. **Concurrent edits.** The API has no version or ETag, so the last save
   wins. This plan does not add a conflict check. The realtime hub could later
   warn "this article was changed by X", but that is out of scope.

## Permissions

`GET /v1/identity/access` already gives the permission numbers. Each action is
shown only when the user has its permission, and the API still enforces it.

| Action | Permission (`ActionType`) |
|---|---|
| Edit fields | `EditArticle` (3) |
| Activate or deactivate | `ActivateArticle` (46) |
| Change partitions | `ChangeArticlePartitions` (44) |
| Pick partitions from a list | `ReadPartition` (52) |

Without `EditArticle` the Edit button is hidden. Without `ActivateArticle` or
`ChangeArticlePartitions`, those controls are hidden inside the form. The
partition picker only offers partitions the user can access (the `partitions`
of the access response).

## Implementation

### Data (`src/Fargo.Web/Articles/`)

- `ArticleEditModel`: the form fields as plain strings, numbers and bools,
  filled from `ArticleDetails`. It keeps the original values so the save can
  send only what changed.
- `ArticleUpdateBuilder` (pure, unit tested): turns the original and the
  edited model into an `ArticleUpdateDto`.
  - A field is sent only when it changed.
  - A field that was cleared sets its `Remove*` flag, for example
    `RemoveMass` or `RemoveLengthX`.
  - It produces the partition add and remove lists from the before and after
    sets.
- `ArticleService` gains:
  - `UpdateAsync(guid, ArticleUpdateDto)`
  - `SetActiveAsync(guid, bool)`
  - `ChangePartitionsAsync(guid, add, remove)`
  - `SearchPartitionsAsync(text)` for the picker (`GET /v1/partitions?search`)
- `NameResolver` gains `Forget(kind, guid)`, so a renamed article shows its
  new name where other articles refer to it.
- `FargoPermissions` gains `EditArticle`, `ActivateArticle`,
  `ChangeArticlePartitions` and `ReadPartition`, and `UserAccess` gains the
  matching `Can*` properties.

### Form (`src/Fargo.Web/Components/Articles/ArticleEditForm.razor`)

- `EditForm` with `DataAnnotationsValidator` and Fluent fields, grouped in the
  same sections as the view (Identification, Physical, Partitions).
- Client-side validation, matching the API contract:
  - Name: 1 to 100 characters.
  - Description: up to 500.
  - External id: 1 to 128.
  - Unit value score: 1 to 10.
  - Mass and lengths: "number unit". Mass units are `mg g kg t oz lb` and
    length units are `mm cm m in ft`, in any case, with an optional space.
  - Shelf life: whole days, 1 or more.
- An "Active" switch, shown with `ActivateArticle`.
- A partition picker, shown with `ChangeArticlePartitions`:
  - The current partitions appear as removable chips, using `PartitionName`.
  - A search box adds a partition.
  - At least one partition must remain, because the API requires it.
- Read-only fields (type, tracking, color, composition) appear as text with a
  note that they cannot be changed here.
- Server validation errors (400/422 problem details) are shown on the
  matching field when the error names one, and otherwise in a message bar at
  the top.

### Save flow (`Articles.razor`)

1. Disable the form and show `Loading` on Save.
2. Send the requests that have changes, in this order:
   - `PATCH` (fields)
   - partitions
   - `is-active`

   `PATCH` goes first because a field error is the most likely failure.
3. The API has no request that covers all three, so a save can partly fail.
   On a failure, stop and tell the user which parts were saved and which were
   not. For example: "Fields saved. Partitions not saved: you do not have
   access to partition X." Keep the form open with the unsaved values.
4. On success:
   - Reload the article details and show them.
   - Update the matching list row (name, active badge) in place, without
     reloading the list.
   - Call `NameResolver.Forget` for the article.
   - Show a toast "Article saved".
5. An expired session goes to `/login?error=expired`, as on the rest of the
   page.

### Unsaved changes

- Selecting another article or a reference link while the form has changes
  asks first ("Discard changes?") with `IDialogService`.
- Leaving the page or closing the tab while the form has changes is guarded
  with `NavigationLock` (`ConfirmExternalNavigation`).
- Cancel without changes closes at once. Cancel with changes asks.

### Grayscale and accessibility

- Follow the `fargo-web` skill.
  - Save is `Appearance.Accent`. Cancel is `Outline`.
  - Errors use `StatusMessage` and the 2px border pattern, never red.
- Every field has a `Label`. Focus moves to the first field when the form
  opens and back to the Edit button when it closes.

## Tests (`tests/Fargo.Web.Tests`)

- `ArticleUpdateBuilder`:
  - With no change, nothing is sent.
  - Each field is sent alone when only it changed.
  - A cleared value sets its `Remove*` flag.
  - The dimension axes are handled independently.
  - Partitions: correct add and remove lists, and no partition in both.
- Measure validation: accepted and rejected inputs for mass and length.
- Shelf life: days are converted to the API `TimeSpan` format.
- `ArticleService`, with the fake HTTP handler already used in
  `UserFargoClientsTests`:
  - `PATCH` sends only the changed fields.
  - Partitions are sent as `PartitionMembershipsChangeDto`.
  - `403` and `422` surface as their typed exceptions.
- `UserAccess`: the new `Can*` properties follow their permission numbers.
- Manual check with the AppHost running:
  - Edit and save each field, then clear an optional field.
  - Toggle active and check the list badge.
  - Add and remove a partition, and try to remove the last one.
  - Sign in as a user without `EditArticle`: the Edit button is hidden.
  - Switch articles with unsaved changes.
  - Rename an article that a kit refers to, and check the kit shows the new
    name.

## Delivery

- One commit: `feat(web): edit articles from the articles page`. A second one
  only if the `NameResolver` or permission changes turn out large enough to
  stand alone.
- Update the `fargo-web` skill with the form pattern:
  - Edit in place.
  - Send only the changed fields.
  - Handle partial failures across endpoints.
  - Guard unsaved changes.

## Risks

- **Partial saves.** The edit spans up to three requests. If one fails, the
  article is half saved. The plan makes this visible, but it cannot prevent
  it without a combined API endpoint.
- **Last write wins.** Two people editing the same article overwrite each
  other silently.
- **Partition picker size.** `GET /v1/partitions` is paged. The picker uses
  server search with a small page, not a full list.
- **Fluent v4 inputs.** Check the v4.14 parameters before use, because
  examples online are often v3 or v5. This applies to `FluentAutocomplete`,
  `FluentNumberField` and `FluentSwitch`.

# Plan: Partitions page and partition creation in Fargo.Web

## Implementation status (done)

Implemented with these decisions:

- Partitions whose parent the user cannot see are plain roots (no placeholder).
- The whole tree is loaded once (`PartitionService.GetAllAsync` pages through
  1000 at a time) and searched in the browser.
- Delete is offered only for a partition without children; the global
  partition can be neither moved nor deleted.
- "New child partition" is in: `Layout/CreateDialogLauncher` opens the create
  dialog on the partition form with `ParentGuid` filled in. The New button uses
  the same launcher.
- After a save or a delete the page reloads the whole tree instead of patching
  it in place: one request, and a move is always shown right.
- Partition names elsewhere (article partitions) link to `/partitions/{guid}`;
  inside forms they do not (`PartitionName Link="false"`).
- Added later: an **Entities** topic lists, per kind the user may read
  (articles, items, users, user groups), the entities placed directly in the
  partition, with a search and pages of 50 (`PartitionEntitiesService`).
  It is rendered only while open.

## Goal

A `/partitions` page that works like `/articles`: a master-detail layout with
the list on the left and the selected partition on the right, edit in place,
and creation from the **New** dialog. The list is a **tree**: each partition is
nested under its parent.

```
+--------------+-------------------------+-------------------------------+
| Nav rail     | Partitions              | Warehouse A          [Edit]   |
|  Home        |  [ search ........... ] |  General | Hierarchy          |
|  Articles    |  v Global               |  Name, description, id        |
|  Partitions* |    v Warehouse A  <-    |  Parent: Global               |
|              |       > Receiving       |  Children: Receiving,         |
|              |       > Shipping        |            Shipping           |
|              |    > Warehouse B        |  [New child partition] [Delete]|
+--------------+-------------------------+-------------------------------+
```

## What the API already offers (no API change needed)

| Need | Endpoint | Permission |
| --- | --- | --- |
| List (filtered to the accessible partitions) | `GET /v1/partitions?page&limit&search&sort` (limit up to 1000) | `ReadPartition` (52) |
| Details | `GET /v1/partitions/{guid}` | `ReadPartition` |
| Create | `POST /v1/partitions` with name, parent (defaults to global), description | `CreatePartition` (15) |
| Edit name and description | `PATCH /v1/partitions/{guid}` | `EditPartition` (17) |
| Move | `PUT /v1/partitions/{guid}/parent` | `ChangePartitionParent` (42) |
| Delete | `DELETE /v1/partitions/{guid}` | `DeletePartition` (16) |

Rules the page has to respect and explain:

- The global partition has no parent. It cannot be moved or deleted.
- A partition cannot be moved under itself or one of its descendants.
- A partition with child partitions cannot be deleted (`Partition.HasChildren`).
- The actor needs access to the partition and to the new parent for create, move
  and delete. Access flows down the tree, so a user sees only the branches under
  the partitions granted to them.
- Limits: name up to 100 characters, description up to 500.

## 1. Data layer (`Partitions/`)

- `PartitionModels.cs`: `PartitionListItem` (guid, name, parent guid, is global),
  `PartitionDetails` and `PartitionTreeNode` (item, children, depth).
- `PartitionTree.cs`, pure and unit-tested:
  - It builds a forest from the flat list. A partition whose parent is not
    visible becomes a root, as `fargo partition tree` does. For a user without
    access to the global partition, the roots are their granted partitions.
  - Siblings are sorted by name with the current culture.
  - A `visited` set guards against a cycle in bad data.
  - `Filter(search)` keeps each match and the path of ancestors to it, and opens
    those ancestors.
  - `Descendants(guid)` gives the set the parent picker must leave out.
  - `Path(guid)` gives the ancestors shown as a breadcrumb in the details.
- `PartitionService.cs` (scoped, over `CurrentUserApi`, like `ArticleService`):
  - `GetAllAsync()` pages through `GET /v1/partitions` with `limit=1000` until
    `HasNextPage` is false, then returns the flat list.
  - `GetAsync(guid)`, `CreateAsync(model)` and `SaveAsync(guid, changes)` send
    one request per topic, in a fixed order, and stop at the first failure (the
    `ArticleSavePart` pattern).
  - `MoveAsync(guid, parentGuid)` and `DeleteAsync(guid)`.
- Caches to clear after a change:
  - `NameResolver.ForgetPartition(guid)` after a rename. Add it next to
    `ForgetArticle`.
  - `UserAccessService.Invalidate()`, which is new, after a create or a move.
    Without it, the 60-second access cache does not list the new partition yet,
    so `NameResolver` would show it as "Restricted" until the cache expires.

## 2. Page `Components/Pages/Partitions.razor`

- The routes are `/partitions` and `/partitions/{PartitionGuid:guid}`. The page
  uses `MainLayout` and needs `ReadPartition`. Without it the page shows the
  same no-permission message as Articles.
- It loads the whole tree once. Selecting a node changes only the route
  parameter. The details load on their own, so the tree is not rebuilt.
- It listens to `CreatedEntities` for "partition". After a create from the New
  dialog, it reloads the tree, selects the new node, opens its ancestors and
  shows "Partition created.".
- The page owns the selected topic, as on the Articles page.
- A `NavigationLock` guards unsaved edits.

## 3. Tree pane `Components/Partitions/PartitionTreePane.razor`

- The header is "Partitions" with an information button (`PartitionHelp.List`)
  and a search box. The search filters the loaded tree in the browser, and its
  summary says how many partitions match.
- The tree is `FluentTreeView` with nested `FluentTreeItem`s. That gives the
  ARIA tree role, expand and collapse with the keyboard, and the selected state.
  Each node shows the `Globe` icon (the same one `PartitionName` uses) and its
  name.
- Expanding:
  - The roots and the path to the selected partition start open.
  - What the user opens or closes is kept while they move between partitions.
  - "Expand all" and "Collapse all" are stealth buttons in the header.
- Empty, loading and error states follow `ArticleListPane`.
- Grayscale: the selected row uses `--fargo-inverse-bg`. Nesting shows by indent
  and the expand chevrons, not by color.
- Size: the API allows 1000 per page and the service pages through the rest, so
  every partition is in the tree. If a user can reach tens of thousands of
  partitions, the fallback is to load children on expand (decision 2 below).

## 4. Details `Components/Partitions/PartitionDetailsPane.razor`

- **Header:**
  - The name, plus a "Global partition" marker for the global partition.
  - **Edit**, shown with `EditPartition` or `ChangePartitionParent`.
  - **New child partition**, shown with `CreatePartition`. It opens the New
    dialog with the parent set to this partition.
  - **Delete**, shown with `DeletePartition`. It is an outline button with the
    `Delete` icon and a confirmation dialog.
  - Delete is disabled, with the reason as a hint, for the global partition and
    for a partition with children. The API still checks both.
- **General topic:** name, description and the identifier
  (`Identifiers.Display`).
- **Hierarchy topic:**
  - The path from the visible root to this partition, as links.
  - The parent, through `EntityReference`. A parent the user cannot see shows as
    "Restricted partition".
  - The direct children, as links, with their count.
  - A note on access inheritance (`PartitionHelp.Hierarchy`).
- Out of scope, possible later topics:
  - The articles and users of the partition. There is no endpoint that lists
    entities by partition for every kind.
  - The partition history (`GET /v1/partitions/{guid}/events`).

## 5. Edit `Components/Partitions/PartitionEditForm.razor`

- The edit uses the same topics as the details, minus anything read-only:
  - **General** sends name and description to `PATCH`. Only changed fields are
    sent, and a cleared description sends an empty text. Shown with
    `EditPartition`.
  - **Hierarchy** sends the parent to `PUT .../parent`. Shown with
    `ChangePartitionParent`, and never for the global partition.
- One topic is saved per request, as on the Articles page. While the open topic
  has changes, the other topics are disabled.
- The model is `PartitionEditModel` with `DataAnnotations` that mirror the API:
  the name is required and up to 100 characters, the description up to 500.
- `PartitionChangesBuilder.Build(original, edited, topic)` works like
  `ArticleChangesBuilder`.
- Parent picker `Components/Partitions/PartitionParentPicker.razor`:
  - It picks a single partition from a search over the loaded tree.
  - It leaves out the partition itself and its descendants, because the API
    rejects a cycle.
  - It shows the path of each option ("Global / Warehouse A"), so partitions
    with the same name in different branches can be told apart.
- After a save:
  - Reload the details and update the node in the tree in place. For a move,
    re-attach the node under its new parent.
  - Clear the caches named in section 1.
  - Confirm with a `StatusMessage`.
- API field errors go through `ServerValidation.Apply` and `ApiErrors`.
  `Partition.HasChildren`, cycle and global-partition errors already have
  `ApiError_` texts, which I will check.

## 6. Create `Components/Partitions/PartitionCreatePanel.razor`

- Add a `CreateOptions` entry: "Partition", "A node of the hierarchy that scopes
  data and access", `RegularIcons.Size24.Globe`, `CreatePartition`.
- The form follows "create with the essentials":
  - The name is required.
  - The parent is required, through `PartitionParentPicker`, and defaults to the
    global partition when the user can access it.
  - The description is optional.
  - There is nothing else to set later, so no "edit afterwards" hint is needed.
- **New child partition** in the details opens the same dialog on the partition
  form with the parent filled in. This needs a small extension of
  `CreateEntityDialog`: an optional start option and a parameter passed to the
  form, for example `CreateSession.Defaults`.
- Disable Create while the request runs.
- After the create, call `CreatedEntities.NotifyAsync("partition", guid)` and
  `Session.Created("/partitions/{guid}")`.

## 7. Navigation and links

- `NavMenu` gets "Partitions" with the `Globe` icon, shown with `ReadPartition`
  (`UserAccess.CanReadPartitions` already exists).
- `PartitionName` and `EntityReference` link an available partition to
  `/partitions/{guid}`. The skill's rule is to link when the page exists, which
  also covers the partition chips on the Articles page.
- `FargoPermissions` gets `CreatePartition`, `EditPartition`, `DeletePartition`
  and `ChangePartitionParent`. `UserAccess` gets the matching `Can*` properties.

## 8. Texts and help

- `Resources/PartitionText.resx` and a `PartitionText` marker hold the page,
  tree, details, edit and create texts, and `Help_*` topics for List, General,
  Hierarchy, Create and Delete. The help is written from
  `docs/concepts/partitions.md`.
- `LayoutText.resx` gets `Nav_Partitions` and
  `Create_Option_Partition[_Description]`.
- `ValidationText` gets the partition name and description messages, if the
  article ones cannot be shared.

## 9. Tests (`tests/Fargo.Web.Tests`)

- `PartitionTreeTests`:
  - A partition with an invisible parent becomes a root.
  - Siblings are sorted.
  - Bad data with a cycle does not loop.
  - The filter keeps ancestors and opens them.
  - `Descendants` and `Path` return the right partitions.
- `PartitionChangesBuilderTests`: only the changed fields are sent, a cleared
  description is sent, and topics are separate.
- `PartitionServiceTests`, with the stub `HttpMessageHandler` of
  `ArticleServiceSaveTests`:
  - `GetAllAsync` pages until `HasNextPage` is false.
  - A save sends PATCH and PUT parent in order and stops at the first failure.
  - Create sends the parent.
- `UserAccessTests` covers the new permission properties.
- `ResourceTests` covers the new `.resx` file automatically.

## 10. Docs and skill

- In `.kiro/skills/fargo-web/SKILL.md`:
  - Mention the tree list pattern (`PartitionTree`, `FluentTreeView`).
  - Mention the cache invalidation after a partition change.
  - Mention the create-dialog defaults.
- Add a status section at the top of this plan when it is done.

## Order of work

1. `PartitionTree`, models, service and their tests.
2. Nav entry, permissions, page and tree pane (read-only).
3. Details pane with both topics, delete.
4. Edit form and parent picker.
5. Create panel, `CreateOptions` entry and New child partition (dialog defaults).
6. Links from partition references, texts, help, skill.
7. Build, tests, grayscale check, manual run in dark and light mode.

## Decisions to confirm

1. **Tree roots for a user without access to the global partition:** their
   granted partitions become the roots, and the hidden ancestors are not shown.
   The alternative is a "Restricted partition" placeholder above them. I suggest
   the plain roots, because the parent topic already says the parent is
   restricted.
2. **Loading:** load the whole tree once and search in the browser (suggested).
   The alternative is to load children on expand and search on the server, which
   only pays off with many thousands of partitions.
3. **Delete:** offered only for a partition with no children (the API rule). The
   page does not offer to delete a whole branch.
4. **New child partition button:** in scope, or only the New dialog for now.

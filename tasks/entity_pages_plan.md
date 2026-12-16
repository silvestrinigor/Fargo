# Plan: Users, Items and Service accounts pages in Fargo.Web

## Implementation status (done)

- Pages `/users` (+ `/users/{guid}`, `/user-groups/{guid}`), `/items` (+ `/items/{guid}`) and `/service-accounts`
  (+ `/service-accounts/{guid}`), in the navigation menu by read permission, with create options in the New dialog
  (User, User group, Item, Assembled kit, Service account).
- Shared pieces: `Shared/TreePane` (the partition tree and the article list moved onto it), `Shared/TopicEditForm`,
  `Shared/DetailsStatus`, `Shared/WizardSteps`, `Shared/PermissionEditor`, `Shared/ActorPartitions`,
  `Common/Hierarchy<T>`, `Common/PermissionCatalog`, `Common/ActorAccess`, `Common/StepValidation`, and the shared
  `fargo-*` layout classes in `wwwroot/app.css`.
- Each topic is one request, so a save either succeeds or changes nothing.
- Password expiration and reset are actions in the user's Password topic, not part of the edit form.
- Moving an item, marking it lost/found, fixing it, disassembling a kit and deleting are actions with a confirmation.
- Service accounts have no search in the API: the page loads them all and searches in the browser.
- Items are searched by the external id of their article (what the API matches). The container picker browses the
  containers level by level, since the API cannot filter containers.
- Assembled kit lists the items of each component by the component article's external id; a component without one
  cannot be listed there (a filter by article on `GET /v1/items` would remove that limit).
- API: `UserSummaryDto.UserGroups`, `ItemSummaryDto.IsContainer` / `ItemDto.IsContainer`, `parentContainer` and
  `rootsOnly` on `GET /v1/items`, and an empty `guids` filter now means "no filter" (it hid every row of every list).
## Decisions (confirmed)

- Users: `UserGroups` (GUIDs) is added to `UserSummaryDto` (API change 1).
- Items: `GET /v1/items` gets `parentContainer` and `rootsOnly` filters and
  `ItemSummaryDto` gets `IsContainer` (API change 2). The tree loads lazily.
- Item label: the article name followed by a short id, the first 8 characters
  of the GUID in upper case (`Steel Bolt M8 · 1D222C38`), built in one place
  (`Identifiers.Short`). The full identifier stays in the details.
- Service accounts are in scope. Audit logs get no page for now.
- Item create: one item per request for now.

## Goal

Add a page for each entity that has no page yet, following `/articles` and
`/partitions`: a master-detail layout, a tree or list on the left, the details
of the selected entity on the right in topics, edit in place, and creation from
the **New** dialog.

| Page | Route | Left pane |
| --- | --- | --- |
| Users | `/users`, `/users/{guid}`, `/user-groups/{guid}` | Tree of user groups, nested by parent group, with each group's users inside it |
| Items | `/items`, `/items/{guid}` | Tree of items, with each container's items inside it |
| Service accounts | `/service-accounts`, `/service-accounts/{guid}` | Flat list, same tree view as articles |

Supply orders are out of scope.

All three left panes use `FluentTreeView` with the `fargo-tree` class, so they
look like the partition and article trees (transparent rows, `--fargo-hover`,
selected gray).

## What the API offers today, and the gaps

| Need | Endpoint | Gap |
| --- | --- | --- |
| Users list | `GET /v1/users?page&limit&search&sort&childOfAnyOfThesePartitions` | `UserSummaryDto` has **no group memberships**. Only `GET /v1/users/{guid}` returns `UserGroups`. |
| Groups list | `GET /v1/user-groups?...` | None. `UserGroupSummaryDto.ParentUserGroup` gives the hierarchy. |
| Items list | `GET /v1/items?...&status&expiresBefore` | No filter by container. `ItemSummaryDto.ParentContainerGuid` gives the parent, but the only way to build the tree is to load every item. The summary has no article type, so "is a container" needs the article. |
| Container contents | `GET /v1/items/{guid}/inventory` | Gives counts per article, not the items. |
| Service accounts | `GET /v1/service-accounts?...` | None. |

### API changes (confirmed)

1. **Users by group.** Add `UserGroups` (GUIDs) to `UserSummaryDto`, so one
   paged load of users is enough to place them in the tree. The alternative,
   a `userGroup` filter on `GET /v1/users`, needs one request per expanded
   group but scales better. Recommended: add `UserGroups` to the summary, since
   user counts are small and the partition tree already loads everything once.
2. **Items by container.** Add `parentContainer` (GUID) and `rootsOnly` (bool,
   items not in any container) filters to `GET /v1/items`, and `IsContainer` to
   `ItemSummaryDto`. The tree then loads the roots paged and each container's
   items when it is expanded. Items can be many, so loading all of them, as the
   partition tree does, is not an option.

Each change needs its handler, its tests, a regenerated `Fargo.Client` and, for
the MCP and CLI, the new parameters.

## 1. Users page (`/users`)

### Tree

- Every visible group is loaded once (`limit=1000`, paged), like partitions. A
  group whose parent the user cannot see is a root.
- Under each group: its child groups first, then its users, each sorted by name
  with the current culture.
- A user who belongs to several groups appears under each of them. All copies
  are selected together, since they are the same user.
- Users in no visible group go under a last root, **Users without a group**.
  This root is UI-only and cannot be selected.
- Icons: `People` for a group (`PeopleTeam` for the administrators group),
  `Person` for a user. Inactive entries get the same "Inactive" badge as
  articles.
- The search filters in the browser over group nameid, user nameid and full
  name, and keeps the path to each match open (reuse the logic of
  `PartitionTree.Filter`, generalised to a `NodeTree<T>` or copied into
  `UserTree`).
- Expand all / collapse all, as on the partition tree.

### Details: user (`/users/{guid}`)

Topics (`FluentTabs`, one endpoint per editable topic):

| Topic | Shows | Edit endpoint | Permission |
| --- | --- | --- | --- |
| General | Nameid, first and last name, description, active, identifier | `PATCH /v1/users/{guid}` | `EditUser` (9) |
| Groups | Memberships, as links to the groups | `PUT .../user-groups` | `ChangeUserGroupMembers` (14) |
| Permissions | Direct permissions, grouped by entity | `PUT .../permissions` | `ChangeUserPermissions` (35) |
| Partitions | Owning partitions and partition access (`PartitionName`) | `PUT .../partitions` | `ChangeUserPartitions` (38) |
| Password | Expiration period, required change date | `PUT/DELETE .../password-expiration`, `PUT .../password` | `ChangeAnotherUserPassword` (10) |

Header actions with their own confirmation: Activate/Deactivate
(`ActivateUser`, 31), Delete (`DeleteUser`, 8). The administrator user hides
the actions the API refuses (deactivate, leave the administrators group,
lose global access) and says why in an information button.

Reset password opens a dialog that sets a new temporary password; the user
must change it at the next sign-in.

### Details: user group (`/user-groups/{guid}`)

| Topic | Shows | Edit endpoint | Permission |
| --- | --- | --- | --- |
| General | Nameid, description, active, identifier | `PATCH` | `EditUserGroup` (13) |
| Hierarchy | Parent (picker that leaves out the group and its descendants), child groups | `PUT/DELETE .../parent` | `ChangeUserGroupParent` (41) |
| Members | Users in the group, links | read-only here; membership is edited on the user | |
| Permissions | As for users | `PUT .../permissions` | `ChangeUserGroupPermissions` (36) |
| Partitions | As for users | `PUT .../partitions` | `ChangeUserGroupPartitions` (39) |

Header actions: Activate/Deactivate (`ActivateUserGroup`, 32), Delete
(`DeleteUserGroup`, 12), New child group (opens the create dialog with
`ParentGuid`, as "New child partition" does).

### Create

Two new `CreateOptions` entries:

- **User**: wizard steps Account (nameid, first and last name, initial
  password, password expiration), Groups (multiple select list of groups),
  Partitions. Permission `CreateUser` (7).
- **User group**: one step with nameid, description, parent group and
  partitions. Permission `CreateUserGroup` (11).

## 2. Items page (`/items`)

### Tree

- Roots: items not in a container, paged with **Load more** like the article
  list (after API change 2).
- A container item can be expanded; its items load on first expand, paged,
  with a "Load more" row at the end of its children.
- Each row: the article type icon (`ArticleTypeIcon`), the article name read
  through `NameResolver.ArticlesAsync` (cached), and the short id (first 8
  characters of the GUID, upper case) to tell items of the same article apart. Badges: Lost, Fixed, Expired,
  as text.
- A restricted article shows "Restricted article" with the lock, as
  `EntityReference` does.
- Search: by article name or external id on the server (`search`), shown as a
  flat result list with each item's container path; clearing the search
  returns to the tree.
- Filters next to the search: status (`ItemStatus`) and "expires before".

### Details (`/items/{guid}`)

| Topic | Shows | Edit endpoint | Permission |
| --- | --- | --- | --- |
| General | Article (link), status, produced and expiry dates, fixed, identifier | | |
| Location | Container path as a breadcrumb; Move (container picker) and Remove from container | `PUT/DELETE .../location` | `MoveItem` (34) |
| Contents (containers only) | Inventory per article and mass/volume usage with maximums | `GET .../inventory`, `GET .../usage` | |
| Partitions | `PartitionName` list | `PUT .../partitions` | `ChangeItemPartitions` (45) |
| History | Movements (`GET .../moviments`), with container names | | `ReadItemEvents` (59) |

Header actions with confirmation: Mark lost / found (`MarkItemLost`, 60), Fix
/ unfix (`FixItem`, 62), Delete (`DeleteItem`, 5), and for kits Disassemble.

### Create

**Item** in `CreateOptions` (`CreateItem`, 4): steps Article (the
`ArticleSelectList`, leaving out inactive and event-tracked articles), Details
(produced at; one item per request),
Location (optional container), Partitions. A second option, **Assemble kit**,
takes a kit article and the component items.

## 3. Service accounts page (`/service-accounts`)

- Flat tree list with search and Load more, like articles. Icon `Bot`.
- Topics: General (client id, description, active; `PATCH`), Permissions,
  Partitions, each with its own endpoint and permission (22, 37, 40).
- Header actions: Activate/Deactivate (33), Rotate secret (43), Delete (21).
- Create (`CreateServiceAccount`, 20): client id, description, partitions.
  After create and after a rotation, a dialog shows the secret **once** with a
  copy button and a warning that it cannot be shown again. The secret is never
  kept in component state after the dialog closes, never logged.
- Read permission `ReadServiceAccount` (23).

## 4. Shared work (do first)

- `Shared/EntityTreePane`: the header, search, summary, empty/error states,
  expand/collapse and `FluentTreeView` shell now in `PartitionTreePane`, with
  the node rendering passed as a `RenderFragment`. Partitions move to it; users
  and items use it.
- `Common/NameResolver`: add `UsersAsync`, `UserGroupsAsync`, `ItemsAsync`
  (item label from its article), `ServiceAccountsAsync`, and the matching
  `Forget*` methods.
- `Shared/PermissionEditor`: permissions grouped by entity, with checkboxes,
  shared by users, groups and service accounts. Labels in a new
  `PermissionText.resx`.
- `Shared/PartitionAccessEditor`: owning partitions and partition access,
  shared by the same three.
- `Shared/ActivationButton`: activate/deactivate with confirmation.
- `PartitionEntityList`: make its user, group and item rows link to the new
  pages.
- `CreatedKinds`: add `user`, `user-group`, `item`, `service-account`.
- `NavMenu`: Users (`People`), Items (`Box`), Service accounts (`Bot`), each
  shown only with its read permission (50 or 51, 49, 23).
- Localization: `UserText`, `ItemText`, `ServiceAccountText` markers and
  `.resx`; help texts in `UserHelp`, `ItemHelp`, `ServiceAccountHelp`, in line
  with `docs/concepts/users-and-groups.md` and `articles-and-items.md`.

## Order of work

Each step ends with a build, the tests and a check in both themes.

1. Shared pieces: `EntityTreePane` (partitions moved onto it, no visual
   change), `NameResolver` additions, `PermissionEditor`,
   `PartitionAccessEditor`.
2. API change 1 (`UserGroups` in the user summary) and client regeneration.
3. Users page: tree, user and group details, edits, create forms.
4. Service accounts page (no API change; small and self-contained).
5. API change 2 (item container filters, `IsContainer`) and client
   regeneration.
6. Items page: tree with lazy containers, details, actions, create.

## Testing

- Unit tests for `UserTree` (multi-group users, unknown parent, cycle guard,
  search keeping paths) and the item tree's lazy loading state.
- Unit tests for each changes builder (send only changed fields per topic).
- API tests for the new filters and summary fields.
- `ResourceTests` passes with the new resources and API error codes.

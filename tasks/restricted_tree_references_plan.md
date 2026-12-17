# Plan: restricted references inside the tree and list views

## Implementation status

- **Users (done).** A user with no group sits at the root; a user in groups the
  actor cannot see appears under one "Group you cannot see · <short id>"
  placeholder per hidden group, and a user also in a visible group is shown
  there too with a lock marker. A flat user list is shown when the actor cannot
  read groups. See `UserTree`, `UserTreePane`, `UserTreeTests`.
- **Items (pending).** Needs the `parentRestricted` API filter below before the
  item tree can group items under the containers the actor cannot see. Until
  then such an item is reachable only by link, and its Location tab already
  shows the container as a locked reference.

## Problem

Visibility follows partition access: an actor sees an entity only when it has
access to a partition the entity is in. A related entity can sit in a partition
the actor cannot reach, so the actor sees one side of a reference but not the
other. The clearest case: the actor can see a **user** but not one of the
**user groups** it belongs to.

The detail panes already handle this. `EntityReference` shows a referenced
entity the actor cannot see as a locked "Restricted ..." line with an info
button, and the user's Groups tab resolves each membership through
`NameResolver`, which returns `Restricted` for a group outside the actor's
access. What is **not** handled is the **tree**: a user whose groups are all
invisible is currently dropped into the "no visible group" bucket, which reads
as "belongs to nothing" when it really means "belongs to groups you cannot
see". The two are different and should look different.

The same shape exists for other hierarchies:

- **Items:** an item can be inside a container in a partition the actor cannot
  reach. In the item tree it is neither a root (it has a parent) nor under any
  visible container, so today it does not appear at all and is reachable only by
  a direct link (for example from a partition's Entities list).
- **Partitions:** already solved. A partition whose parent the actor cannot see
  becomes a root. This is the precedent to stay consistent with.

## Goal

Represent a restricted *parent* in the tree with a placeholder node **per
restricted parent**, grouping the entities whose real parent the actor cannot
see, so the structure never silently hides an entity, never misrepresents why it
sits where it does, and keeps entities under different hidden parents apart.

## Vocabulary (keep consistent with `ReferenceState`)

Each reference already resolves to one of: `Available`, `Loading`,
`Restricted` (the API answers 404 for both "no partition access" and "deleted",
on purpose), `NoPermission` (the actor lacks the read permission for that kind),
`Unavailable` (a transient failure). The tree work reuses these; it does not
invent new ones.

Distinguish, for a child whose parent is not shown:

- **No parent at all** — a user in zero groups, an item in no container. Belongs
  at the root. (Users: done. Items: already the `rootsOnly` set.)
- **Parent exists but is restricted** — the child knows its parent's GUID (the
  summary carries it) but the actor cannot load that parent. Belongs under the
  placeholder node **for that specific parent GUID**, not at the root, not under
  "no parent", and not mixed with children of a different hidden parent.

The child's own summary gives enough to tell these apart without more requests:
`UserSummaryDto.UserGroups` lists every membership GUID even when the actor
cannot see the group; `ItemSummaryDto.ParentContainerGuid` is set when the item
is in a container. "Restricted" is then "has a parent GUID that is not in the
set of parents the actor could load".

## 1. Users tree

### Classify each visible user

- `visibleMemberships` = memberships whose group is in `Tree.Groups`.
- If `visibleMemberships` is non-empty: show the user under each, as today. If
  it *also* has memberships the actor cannot see, mark the row (below).
- For each membership whose group the actor **cannot** see, show the user under
  a placeholder node **for that group GUID** (see below). A user in two
  invisible groups appears under two placeholders; a user with a visible group
  and an invisible one appears under both the real group and the placeholder.
- A user with no memberships at all is a root leaf, next to the groups (done).

`UserTree` keeps `Ungrouped` (no memberships) and adds a grouping
`RestrictedGroups`: a map from each invisible group GUID (that at least one
visible user belongs to) to the users in it, built from the membership GUIDs it
already holds. A user with no visible membership is no longer a single
"restricted" bucket; it is placed under each of its invisible groups.

### The placeholder nodes — one per restricted group

The actor cannot load an invisible group's name, but it does know its GUID from
the users' membership lists, and two users in the same invisible group share the
same GUID. So render **one placeholder node per distinct invisible group GUID**,
each holding the users that belong to that group. Two users in two different
invisible groups produce two separate placeholders; two users in the same
invisible group share one.

- A non-selectable `FluentTreeItem` per invisible group GUID, at the end of the
  roots, lock icon (`RegularIcons.Size16.LockClosed`), label from a resource key
  with the group's short id to tell them apart, for example
  `Tree_RestrictedGroup` → "Group you cannot see · 1A2B3C4D"
  (`Identifiers.Short(groupGuid)`, the same convention items use).
- One `InfoButton` pattern (shared text, not per node) explaining: "This is a
  group in a partition you have no access to. You can see these members, but not
  the group itself. Ask an administrator for access to see it."
- The placeholders are sorted by their short id so their order is stable, and
  they come after the real root groups and the ungrouped root leaves.
- The nodes cannot be nested: the actor cannot see an invisible group's parent,
  so each invisible group is a flat root placeholder, even if the real groups
  are nested.

### When the actor cannot read groups at all

If the actor lacks `ReadUserGroup`, no group loads, so every membership is
invisible and the tree would be a wall of placeholders labelled only by short
id, with no readable group name anywhere. That is noise, not information.
Recommended: when the actor has no `ReadUserGroup` permission, show users as a
flat root list and omit placeholders entirely (there is no group dimension to
show). Show placeholders only when the actor *can* read groups but lacks access
to some of them. Decide this from `UserAccess.CanReadUserGroups`, passed into
the pane.

### A user with a hidden membership but a visible one too

It already shows under its visible group(s) and, per the classification above,
also under the placeholder for each invisible group. Additionally mark the row
with a small lock (`slot="end"`, a quiet lock icon with a `Title`) when it has
at least one membership the actor cannot see, so a row under a real group still
tells the truth. The exact count stays in the user's Groups tab (the restricted
summary is already there). Optional; can be a follow-up.

### Search and counts

- The browser filter keeps a user under a placeholder when it matches, exactly
  as it keeps it under a group today (`UserTree.Filter`). A placeholder shows
  when at least one of its users matches.
- The tree summary stays "N groups, M users"; placeholders are not groups and
  are not counted as such. A separate count of restricted groups can be added if
  useful.

## 2. Items tree

Same shape, but blocked by an **API gap**: there is no way to ask for "items
whose parent container I cannot access". `rootsOnly` returns items with no
parent; it does not return items whose parent is merely invisible.

Options, to decide before building:

1. **API filter.** Add `parentRestricted` (bool) to `GET /v1/items`, returning
   items the actor can see whose `ParentItemContainerGuid` is set but points at a
   container the actor cannot access, and expose that parent GUID in the summary
   (`ParentContainerGuid` is already there). Then the item tree groups those
   items by their parent container GUID and adds **one placeholder root per
   invisible container**, labelled "Container you cannot see · <short id>", each
   holding the items in it, loaded and paged like any other level. Two items in
   two different invisible containers give two placeholders; two in the same one
   share it. This mirrors the per-group users design and is the recommended path.
2. **Widen `rootsOnly`.** Make `rootsOnly` also include items whose parent is
   inaccessible. Simpler, but it conflates "on its own" with "inside a hidden
   container" and cannot separate one hidden container from another, which is the
   very confusion this plan removes. Not recommended.

Until the API supports option 1, document the limitation: an item inside a
container the actor cannot see is reachable only by link (its own page, the
partition Entities list, or search), not by browsing the tree. The item's own
Location tab already shows the restricted container as a locked reference.

## 3. Shared pieces

- A small `Shared/RestrictedParentNode` (or a documented pattern on `TreePane`):
  a non-selectable tree item with a lock icon, a localized label that includes
  the restricted parent's short id, and an info button, so users, items and any
  future tree render a per-parent placeholder the same way.
- One help text per kind in `ReferenceText.resx`
  (`Help_RestrictedGroup_*`, `Help_RestrictedContainer_*`), worded like the
  existing `Help_Restricted_*` entries and kept in line with
  `docs/concepts/permissions.md`.
- Naming rule: a placeholder is named after the **restricted parent** it stands
  for ("Group you cannot see · <short id>", "Container you cannot see · <short
  id>"), never after the child, because the child is visible; it is the parent
  that is restricted. The short id distinguishes one hidden parent from another.

## 4. Testing

- `UserTree`: a user with no memberships lands in `Ungrouped`; a user whose
  memberships are all invisible is placed under one placeholder per invisible
  group GUID; a user with one visible and one invisible membership appears under
  the visible group (flagged as having a hidden one) and under the invisible
  group's placeholder.
- `UserTree`: two users in the same invisible group share one placeholder; two
  users in different invisible groups get two placeholders.
- `UserTree`: with no readable groups, every user is a plain root and there are
  no placeholders.
- Search keeps a matching user under its placeholder and opens nothing extra.
- Items (after the API filter): items are grouped into one placeholder per
  invisible container, each separate from the `rootsOnly` set and from each
  other.
- API tests for the new `parentRestricted` filter if option 1 is taken.

## Out of scope

- Telling "no access" apart from "deleted": the API answers both with 404 on
  purpose, and the UI must not try to distinguish them.
- Showing the names or partitions of entities the actor cannot see.

## Open questions

1. Users tree with no `ReadUserGroup`: flat list with no placeholder
   (recommended), or always show the placeholder?
2. Items: add the `parentRestricted` API filter (recommended), or leave hidden
   items link-only for now?
3. The hidden-membership lock marker on a user row: in this change or a
   follow-up?

# Plan: handle entities the user cannot access

## Implementation status (done)

Decisions: show restricted references with the text and a lock, never hidden;
no GUID anywhere for them (not even a tooltip); no link to a restricted article.
The Stock note and the API follow-ups below are not done.

## The problem

An entity the user can read can refer to entities the user cannot read:

- a kit whose component is in a partition the user has no access to;
- a pack or variation whose source article is out of reach;
- a container whose allowed articles include one out of reach;
- an article that belongs to a partition the user cannot access, or a user
  without the `ReadPartition` permission at all.

Today the web app treats all of these like a failed name lookup.

- It shows a raw GUID.
- It still renders a link to the restricted article. Opening it shows
  "Article not found".
- In the edit form, a restricted partition can be removed, and the API then
  refuses the whole save with `403`.

## What the API does (checked in the code)

- `GET /v1/articles/{guid}` returns every reference GUID: kit components, pack
  and variation sources, allowed articles and partitions. It does this whatever
  the caller can access, so the web app does know that a reference exists.
- Reading an article outside the caller's partitions returns `404`, the same as
  a deleted one. This is deliberate: the API does not reveal whether an entity
  it hides exists. The web app therefore cannot and should not tell "no
  access" from "deleted" for articles.
- Reading a partition:
  - without `ReadPartition`: `403`;
  - outside the caller's access: `404`.
- `GET /v1/identity/access` already returns the partitions the user can
  access, expanded down the tree. For partitions, the web app knows
  "restricted" without any request.
- Changing partitions needs access to every partition touched. Removing a
  restricted partition from an article is refused.

## Decisions to confirm

1. **Wording.** Recommended: "Restricted" plus the kind, for example
   "Restricted article" or "Restricted partition", with a lock icon and an
   information button. The text explains: "You cannot see this article. It is
   in a partition you have no access to, or it no longer exists." The
   alternative is to hide restricted references completely. That hides that
   the kit has more components than shown, which matters for stock and
   assembly.
2. **GUID.** Recommended: keep the GUID only in the tooltip and the details,
   in upper case, so an administrator can still look it up. Do not show it as
   the name.
3. **Links.** Recommended: no link to a restricted article. It would only open
   "not available".

## Design

### One state per reference

`NamedReference` becomes a reference with a state:

| State | When | Shown as |
|---|---|---|
| `Loading` | The name is being read. | "Loading..." |
| `Available` | The name was read. | Icon + name, linked when the entity has a page. |
| `Restricted` | `404`, or a partition outside `UserAccess.Partitions`. | Lock icon + "Restricted article/partition", no link, GUID in the tooltip. |
| `NoPermission` | The user lacks the read permission for that kind (`403`, or no `ReadPartition`). | Lock icon + "Partition (no permission to read partitions)". |
| `Unavailable` | Server or network error. | "Name unavailable", with a retry on the next view (not cached). |

`NameResolver` returns a result per GUID (state and name) instead of a
dictionary of names:

- **Partitions:** it first checks `UserAccess`. A partition outside the access
  set is `Restricted` with no request. Without `ReadPartition` every partition
  is `NoPermission` with no request. This also cuts requests.
- **Articles:** `404` gives `Restricted`. Only `Available` and `Restricted`
  are cached for the circuit. Errors are not cached.

### Shared display components

- `Shared/EntityReference.razor`:
  - renders the icon, name and link for `Available`;
  - renders the lock and the restricted text for the other states, with the
    GUID tooltip;
  - takes the kind (article, partition, and later item or user) to pick the
    icon and the words.
- `PartitionName` and the article reference links in the details pane switch
  to it.
- A restricted reference has an information button with `HelpTopic`
  `Restricted`, which explains partitions and access in two sentences.

### Article view

- **Composition:**
  - A kit lists every component.
  - Restricted components show as restricted, with their quantity still
    shown, because the quantity is part of the kit definition.
  - A summary line appears when some are restricted: "1 of 3 components is
    restricted."
  - The same applies to pack and variation sources and to allowed articles.
- **Partitions:**
  - Restricted partitions show as restricted.
  - Without `ReadPartition`, a note in the topic explains why no names show.
    The tooltip still has the GUIDs.
- **Opening a restricted or deleted article by URL:** replace "Article not
  found" with "This article is not available. It does not exist or is in a
  partition you have no access to."

### Edit form

- A restricted partition chip has no remove button. Its tooltip says "You have
  no access to this partition, so you cannot remove it." The API would refuse
  the save otherwise.
- The partition search already offers only accessible partitions, so nothing
  changes there.
- The composition stays read-only, as it is today.

### Create form

- No change. The pickers only offer what the user can access.

### Stock

- The stock figures come from the API for the article as a whole. Whether they
  include units in containers the user cannot access is an API rule, not a
  web one.
- Add one sentence to the Stock information text once the rule is confirmed
  with the API. Until then, no change.

## API follow-ups (not in this increment)

- **Batch name lookup.** A kit with many components costs one request per
  component. A `GET /v1/articles?guids=...` (or a `names` endpoint) that
  returns the accessible ones would replace them with one request. The rest
  would then be restricted by elimination.
- **Existence leak.** The article DTO exposes the GUIDs of inaccessible
  references. That reveals that a hidden article exists and how many there
  are. If that matters, the API could return only a count of restricted
  references. That is a product decision for the API, and the web design
  above works either way.

## Tests (`tests/Fargo.Web.Tests`)

- `NameResolver`:
  - partition outside the access set gives `Restricted` with no request;
  - no `ReadPartition` gives `NoPermission` with no request;
  - article `404` gives `Restricted` and is cached;
  - `500` or a network error gives `Unavailable` and is not cached;
  - a readable name gives `Available`.
- `EntityReference`:
  - no link and the lock icon for restricted states;
  - the GUID in the tooltip, upper case.
- Kit summary: the "n of m components is/are restricted" text, singular and
  plural.
- Edit form partitions: no remove for a restricted chip, and the save never
  sends a restricted partition in `partitionsToRemove`.
- Manual check with the AppHost running, using a second user that has access
  to one partition only:
  - a kit with one component in another partition;
  - an article in two partitions, one of them restricted;
  - a user without `ReadPartition`;
  - opening a restricted article by URL;
  - trying to remove a restricted partition.

## Delivery

- One commit: `feat(web): show references the user cannot access as
  restricted`.
- Update the `fargo-web` skill. Every reference uses `EntityReference`, and
  restricted references are never links and never show a GUID as their name.
- Note the two API follow-ups in `tasks/` if you want them tracked.

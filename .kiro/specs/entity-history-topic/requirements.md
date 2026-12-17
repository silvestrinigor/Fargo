# Requirements — Entity History topic

## Overview

Add a **History** topic (tab) to the details view of each core entity in
Fargo.Web, showing that entity's own events as a one-line-per-event list,
newest first. The backend already exposes a dedicated events endpoint per
entity; this work is almost entirely in `src/Fargo.Web`.

"History" is the chosen name over "Events": it is already the item tab's name,
it is plain language, and it covers every event type (created, edited, moved,
activated, and so on).

## In scope

Articles, partitions, users, user groups, service accounts, items.

## Out of scope

- Stock events (`/v1/stock-events`). Items show **direct item events only**
  (`/v1/item-events?itemGuid=`).
- Creating, editing or deleting events. The topic is read-only.
- Backend/API changes. The endpoints, DTOs and permissions already exist.
- A cross-entity, global history/audit page.

## Backend facts this builds on (already present)

Each endpoint is filterable by its own entity guid and returns a
`PagedResultOf*EventDto` with `page`, `limit`, `sort`, `eventType`, `actorGuid`,
`periodStart`, `periodEnd`:

| Entity | Endpoint | Entity filter | API permission |
|---|---|---|---|
| Article | `/v1/article-events` | `articleGuid` | `ReadArticleEvents` (47) |
| User | `/v1/user-events` | `userGuid` | `ReadUserEvents` (53) |
| User group | `/v1/user-group-events` | `userGroupGuid` | `ReadUserGroupEvents` (54) |
| Service account | `/v1/service-account-events` | `serviceAccountGuid` | `ReadServiceAccountEvents` (55) |
| Partition | `/v1/partition-events` | `partitionGuid` | `ReadPartitionEvents` (56) |
| Item | `/v1/item-events` | `itemGuid` | `ReadItemEvents` (59) |

An event DTO carries `Guid`, `ActorGuid`, the entity guid, `EventType` (int),
`OccurredAt`, and for edits a `ChangedFields` list (field names only, never
values). Only `CanReadItemEvents` is currently surfaced in
`UserAccessService`.

## Requirements

### R1 — History topic on every in-scope pane
**As** a user with the matching read permission, **I want** a History tab in
each entity's details pane **so that** I can see what happened to that entity.

- WHEN the user opens an entity's details AND has the matching `CanRead*Events`
  permission THEN the pane SHALL show a **History** tab.
- WHEN the user lacks that permission THEN the History tab SHALL NOT be shown.
- The tab SHALL appear after the entity's other topics.

### R2 — Lazy load
- WHEN the History tab is first activated THEN its events SHALL be fetched, not
  before (matching the existing item History and partition Entities tabs).
- WHILE the fetch is in flight THE pane SHALL show a progress indicator.
- IF the fetch fails THEN an error message SHALL be shown.
- IF there are no events THEN an empty-state message SHALL be shown.

### R3 — One-line summary per event
- Each event SHALL render on one line: event type (localized), when (local
  time), and who (the actor, resolved to a name via `NameResolver`; restricted
  or unknown actors shown as the existing reference components do).
- Events SHALL be ordered newest first.

### R4 — Items show direct events only
- The existing item **History** tab SHALL be upgraded in place to read
  `/v1/item-events?itemGuid=` instead of `/items/{guid}/moviments`.
- Item stock events SHALL NOT appear.
- The tab keeps the name "History".

### R5 — Paging with "Load more"
- The list SHALL load a first page and offer a **Load more** control when more
  events exist, appending older events as pages are fetched.

### R6 — Localized labels
- Every entity's event-type values SHALL have localized labels in the existing
  per-entity `.resx` files.
- No raw enum integers or names SHALL be shown to the user.

### R7 — Behavior preserved elsewhere
- No change to other tabs, actions, or permissions beyond adding the History
  topic and its five new access flags.

## Open question

- R5 assumes a "Load more" button. Confirm versus a fixed recent count.

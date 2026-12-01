# 28 Lost and found items

Original: `item_operations_implementation.txt`. Verdict: valid. Replace the background operation with a synchronous
transaction. Event-tracked stock is the open question.

## Task summary

Add an item status with `Lost`, endpoints to mark an item lost and found, events (`ItemLost`, `ItemFound`), lost
containers make their contents lost, lost items are ignored by inventory and capacity (with an
`ignoreLostItems=false` override), nothing can be inserted in a lost container, and the item stays in its parent while lost.

## Current state

- `Item` has no status. `ItemEventType` is `Moviment, Creation, Deletion`; `ItemEvent` rows are one per operation.
- Inventory is computed in raw SQL in `ItemRepository`/`ArticleRepository` (current, at an instant, with descendants,
  event-based). All of them must learn about status.
- Point-in-time inventory reconstructs from events and from `item_parent_container_history` (temporal). Status changes
  must be reconstructable too, or point-in-time results would show lost items as present.

## Changes to the task

- **Synchronous, not a pending operation.** One transaction updates the root item and its descendants. The descendant
  set is already read by `GetContainedDescendantGuidsAsync`; the cost is one recursive query and one `UPDATE ... WHERE guid
  = ANY(...)`. The proposed `operation id + 202 Accepted + background service` adds a state machine, partial failure
  states and polling for something that fits one transaction. Revisit if a container with more than ~10k descendants is
  a real case, and then cap it with a clear error.
- **Same endpoint for found.** Task says reuse `/items/{guid}/lost`. Use `PUT /items/{guid}/lost` with
  `{ "isLost": true|false }` like the other `is-active` toggles. The suggested workflow also used `POST /found`; skip it.
- **Event-based stock** has no status or item row. "Lost" for event-tracked stock is a movement out (Deletion with reason
  Lost). Add `ItemEventType.Lost = 4`, `Found = 5` and give event-tracked loss a `NewLostEvent(article, container, qty)`
  (quantity leaves the container's inventory like a deletion, but is reported separately), and found a `NewFoundEvent`.
  Entity-tracked items get `ItemLost`/`ItemFound` events with the same type.

## Plan

1. Core: `ItemStatus { Active=1, Lost=2 }` with lookup `item_status_types`. `Item.Status`, `MarkLost()`, `MarkFound()`
   (idempotent). `PlaceInsideContainer(parent)` throws if the parent is lost. A lost item cannot be moved
   (`EditItem`/`MoveItem` paths reject it), and a fixed rule stays.
2. Lost container: `ItemService.MarkLostWithDescendantsAsync`. Descendants get status `Lost`, each gets an `ItemLost`
   event with `fromContainer = current parent`, `toContainer = same parent` (it stays inside the parent but is
   reported lost). Found reverses only the items that were lost **by this operation** or all lost descendants; keep it
   simple: found restores the root and all descendants that are lost.
3. Found with a parent: task says "informing the parent container that it was found" and "parent container updates if
   different". Accept an optional `parentContainerGuid` in the found body; when it differs, apply the move (with the
   usual container validations: allowed articles, mass capacity from plan 24, no cycle) in the same transaction and
   record `ItemFound` as the destination event. Reject if the parent is lost.
4. Events: `ItemEventType.Lost`/`Found` plus the movement semantic (task: "ItemLost + movement removing from the parent").
   Choose the model: the event row carries `FromItemContainerGuid = parent` for `Lost`, `ToItemContainerGuid = parent` for
   `Found`. Inventory-at-instant SQL treats `Lost` as leaving and `Found` as entering. Update both SQL paths.
5. Queries: `ItemDto.status`, list filter `status`, inventory/capacity queries gain `ignoreLostItems` (default true).
   `GET /items` returns lost items too by default (they exist); filter by status. Capacity (plans 25, 26) excludes lost.
6. Permissions: new `MarkItemLost` action, or reuse `MoveItem`. Recommended a new action, since losing items is an
   inventory-adjustment right. Add to the permission migration.
7. Audit: `ItemSetLost`. Outbox: `item.lost`, `item.found` (plan 20).
8. Clients, CLI `fargo item lost|found`, MCP, docs.

## Tests

- Single item, container with nested items, idempotency, reject insert into lost container, reject move of lost item.
- Inventory current and at instant with and without `ignoreLostItems`.
- Found into a different parent respects allow-list, mass and cycle checks.
- Event-tracked lost and found quantities keep inventory sums consistent.

## Depends on

Plans 12, 13 (event shape), 24 (capacity on found), 20 (outbox). Blocks plan 30 (the example message is `ItemLost`).

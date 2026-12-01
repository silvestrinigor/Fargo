# 12 Event-based stock always lives in a container

Original: `item_event_based_dont_exist_outiside_container.txt`. Verdict: valid, but it changes several flows.

## Rule

- Event-tracked stock is always inside a container. A creation needs a destination container; a movement needs
  both; a deletion needs an origin container.
- Moving stock to "no container", or deleting it, takes it out of the system.
- Entity-tracked items may still have no parent container and still exist.

## Current state

- `ItemEvent.NewCreationEvent(article, container?, ...)` accepts a null container (`toNoContainer: true`).
  `NewDeletionEvent` accepts a null origin. `NewMovimentEvent` accepts a null origin or destination (not both).
- The null destination of a movement is the same thing as a deletion, so there are two ways to remove stock.
- `SupplyOrderReceiveCommand` creates the event in `order.ReceivingContainer`, which may be null.
- Inventory SQL (`ItemRepository.GetEventInventoryInfoByGuidAsync`, `ArticleRepository.GetEventInventoryInfoByGuidAsync`)
  sums events per container and article, so a null-container creation counts as stock "outside".
- `ItemEventCreateDto` and the CLI (`fargo item event create/move/delete`) make the container optional.

## Plan

1. Core: in `ItemEvent`, for event-tracked factories:
   - `NewCreationEvent(article, Item container, ...)` container required.
   - `NewDeletionEvent(article, Item container, ...)` container required.
   - `NewMovimentEvent(article, Item from, Item to, ...)` both required and different.
   Entity-based factories (`NewItemCreatedEvent`, `NewItemMovedEvent`, `NewItemDeletedEvent`) keep nullable parents.
   Message text: "Event-tracked stock must be inside a container."
2. DTO validation in `ItemEventCreateDto` and the handler: reject missing containers with a 400-class domain error.
3. Supply orders: receiving into event-tracked articles requires `ReceivingContainer`. Validate in `SupplyOrder.Place`
   (so it fails early, not at receive) when any line is event-tracked.
4. Existing data: legacy rows with null containers are history. Do not rewrite them. Inventory queries keep counting
   them as today, so past totals do not change. Add a one-off report query in the migration notes listing the
   event-tracked stock currently outside containers, so the owner can move it into one.
5. Remove the null-container branches from the CLI/MCP options (`--container` becomes required for create/delete,
   `--from`/`--to` required for move) and update the examples in the command help.
6. Container deletion: when a container item is deleted, event-based stock recorded inside it becomes out of the
   system. It must not appear in the inventory of any container. Add a test; plan 13 removes the FK that currently
   nulls the container guid on delete.
7. Docs: `docs/concepts/articles-and-items.md`, `docs/server/domain-model.md`.

## Finding while implementing

The event inventory SQL (`ArticleRepository`, `ItemRepository`) counted only `Moviment` events, so creations and deletions did not change stock,
and a receipt could only be recorded as a movement from no container. With that rule enforced, no way to add stock would have been left,
so every event type now counts, and the article total counts only containers that still exist. Creations and deletions recorded before
this change, including supply order receipts, now appear in the totals.

## Tests

- Each factory rejects a missing container; entity-based factories still allow it.
- Supply order with an event-tracked line and no receiving container fails at place.
- Inventory excludes stock of a deleted container.

## Depends on

Plans 10 and 11 (same event model). Blocks plan 13.

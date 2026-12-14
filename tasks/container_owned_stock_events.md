# Container-owned stock events

Remove `ArticleItemEvent`. Every event belongs to an item, so access follows that item's partitions.
Event-tracked stock has no item, so its events belong to the container that holds it.

## Why

`ArticleItemEventRepository` filters on `Article.Partitions`: anyone who can see an article sees the stock events
of every container. `ItemEventRepository` already filters on `Item.Partitions`.

## Decisions

- No compatibility layer. The system is in development: refactor and delete.
- Legacy stock events (no container, or a container that no longer exists) are dropped by the migration.
- Deleting an item or container deletes its events. No tombstone.
- The `/article-item-events` route is removed entirely, for both `GET` and `POST`, together with the
  `article-item.*` routing keys and `ReadArticleItemEvents`. Stock history is read from `/item-events`.
- Recording event-tracked stock still needs an entry point, because those articles have no items. It moves to a new
  route that is not named after article item events. Proposed: `POST /stock-events`, one request per operation,
  idempotent, returning the correlation for a move. Final name decided in phase 4.
- A stock event carries only what concerns its container. It names no other container and no item; those follow
  their own access rules. `CorrelationGuid` is the only link between the events of one operation.
- Entity-tracked items write container stock events too, for history only. What is specific to the item stays in
  the item's own events.

## Model

`ItemEvent` gains the fields of stock events. For those events `ItemGuid` is the container.

| Field | Meaning |
|---|---|
| `ArticleGuid?` | The stocked article. Foreign key, cascade on article delete. |
| `Quantity?` | Strictly positive. Whether it adds or takes away comes from `StockEffect`. 1 for an entity item. |
| `StockEffect?` | `Increase` or `Decrease` of the own stock of the owning container: what is directly in it, nested containers not included. |
| `CorrelationGuid?` | Groups the events of one operation: the halves of a move, a kit assembly, or an entity item's event and its container events. Never unique. |

`FromItemContainerGuid` / `ToItemContainerGuid` stay null on stock events. They are used only by the item's own
events.

New `ItemEventType` values (append-only): `StockAdded` 12, `StockRemoved` 13, `StockMovedTo` 14, `StockMovedFrom` 15,
`StockLost` 16, `StockFound` 17, `StockConsumed` 18, `StockProduced` 19, `StockOpeningBalance` 20.

### Moves

A move writes one event per container in one save: `StockMovedTo` owned by the origin, `StockMovedFrom` owned by the
destination. Both get the same `OccurredAt`, taken once, and the same `CorrelationGuid`. The factory returns both, so a
pair cannot be half-written.

- A reader sees the events of the containers it can access. `GET /item-events?correlationGuid=` returns only those.
- Lists sort by `OccurredAt`, then `StockEffect` (Decrease before Increase), then `Guid`.
- Compaction uses one cutoff per article, so a pair is never split.

### Nested containers

Stock moved from container Y into container X, where X is inside Y, is a `StockMovedTo` of Y and a `StockMovedFrom` of
X. The names say where the stock went, not that it left. Scoped inventory queries (a container plus its descendants)
count both halves, so they cancel; a query on the own stock of Y alone sees a decrease.

### Entity-tracked items

One operation writes the item's own event and the container events, all with the same correlation. Container events
are one unit of the item's article and do not name the item.

| Item operation | Item event | Container events |
|---|---|---|
| Create in S1 | `Created` | S1 `StockAdded` |
| Move S1 to S2 | `Moved` | S1 `StockMovedTo`, S2 `StockMovedFrom` |
| Take out of S1 to loose | `Moved` | S1 `StockRemoved` |
| Place a loose item in S2 | `Moved` | S2 `StockAdded` |
| Delete in S1 | none, cascades | S1 `StockRemoved`, which stays |
| Lost in S1 | `Lost` | S1 `StockLost` |
| Found in S2 | `Found` | S2 `StockFound` |
| Consumed by a kit | `Consumed` | origin `StockConsumed`, assembly correlation |
| Restored by disassembly | `Restored` | destination `StockProduced`, assembly correlation |
| Expired, fixed, unfixed, partitions, capacity | as today | none |

- Items inside a moved container do not change container, so they get no events.
- Deleting a container deletes its events and the items inside it with their events. Its parent gets `StockRemoved`
  for the container itself.
- Moving a lost item records its container events like any move. They never count as stock.

### Stock calculation

- Event-tracked stock of an article in a container is the sum of its stock events: `Increase` adds, `Decrease`
  subtracts.
- Entity-tracked stock still comes from the `items` table. Inventory queries on events filter to event-tracked
  articles, so entity container events are never counted. `Article.TrackingMode` is `init`-only, so the filter is
  stable.
- `ContainerMetricsCalculator` takes lost entity items from `items.status` and only event-tracked rows from the
  ledger. Its lost/found sum moves to stock events filtered the same way.

## Phases

1. **Core.** Done: fields, enum values, factories for event-tracked stock and for entity items, correlation on item
   events, unit tests. `ArticleItemEvent` stays until phase 3 so the build stays green.
2. **Persistence.** Done: `ItemEventConfiguration`, `stock_effects` reference table, indexes on
   `(ArticleGuid, ItemGuid)` and `CorrelationGuid`, migration `ContainerOwnedStockEvents` that backfills `item_events`
   (a move becomes two events correlated by the old event guid) and drops legacy rows, a trigger that marks the
   container of a stock event for metrics, and the article mass and volume triggers pointed at `item_events`. Audit
   logs of the removed command become `Legacy`.
3. **Write path, event-tracked stock.** Done: `POST /item-events/added`, `removed`, `moved`, `lost`, `found`,
   `assembled`, `disassembled`, one command each (`StockAddCommand` and so on, audit types 1001 to 1007). A move and an
   assembly return their correlation. `ArticleItemEventCreateCommand` and `/article-item-events` are removed. The inbox
   maps its stock messages to the new commands.
4. **Read path.** Done: inventory, container metrics, assembly availability and compaction read `item_events`.
   Retention compacts stock events of event-tracked articles on the item event retention and never purges them.
   `/item-events` has the stock fields and the `articleGuid` and `correlationGuid` filters, and lists a decrease before
   an increase at the same instant.
5. **Outbox.** Done: stock events publish as `item.stock-*` about the container, with its partitions and name, and no
   other container or item. Opening balances publish nothing.
6. **Write path, entity items.** Done: `ItemCreate`, `ItemDelete`, `ItemSetLocation`, `ItemRemoveFromContainer`,
   `ItemSetLost`, `ItemAssemble`, `ItemDisassemble` and `SupplyOrderReceive` record the container stock events, with
   one correlation shared with the item's own event. `item.deleted` comes from the deleted `Item` entity; the delete
   handler removes the contained items through the change tracker so each is published.
7. **Surfaces.** Done: Kiota client, CLI (`fargo item event add|remove|move|lost|found|assemble|disassemble`), MCP,
   simulation worker, WorkflowTest, docs. Inbox message types are `StockAdded`, `StockMoved`, `StockRemoved`,
   `StockLost` and `StockFound`.
8. **Drop.** Done: migration `DropArticleItemEvents` removes `article_item_events` and `article_item_event_types`,
   event type 0 with its retention settings, and the `ReadArticleItemEvents` permission (19) with its grants. The
   compaction record is `ArticleStockCompaction`, table `article_stock_compactions`, renamed in place so the stock
   history horizons stay. The `article-item` integration type and the `article-item-event-types` catalog are gone.
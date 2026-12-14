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
2. **Persistence.** `ItemEventConfiguration`, `stock_effects` reference table, indexes on `(ArticleGuid, OccurredAt)`
   and `CorrelationGuid`, migration that backfills `item_events` and drops legacy rows. Run old and new inventory SQL
   on the same data and compare.
3. **Write path.** Switch every handler to the new factories, then delete `ArticleItemEvent`:
   `ArticleItemEventCreate`, `ItemCreate`, `ItemDelete`, `ItemSetLocation`, `ItemRemoveFromContainer`,
   `ItemSetLost`, `ItemAssemble`, `ItemDisassemble`, `SupplyOrderReceive`, `CompactArticleStock`.
4. **Read path.** Rewrite `GetEventInventoryInfoByGuidAsync`, `ContainerMetricsCalculator` and
   `ItemStockHistoryRepository` on `item_events`. Add the `correlationGuid` filter and stock fields to
   `/item-events`. Remove the article-item-events query and endpoint; add the new write endpoint.
5. **Outbox and realtime.** Mirror stock events as `item.*`, schema version 5, container partitions on each message.
   Replace the `item.deleted` trigger. Update `NotificationDataPolicy`.
6. **Surfaces.** Generated client, CLI, MCP, inbox handlers, simulation worker, WorkflowTest, docs.
7. **Drop.** Remove `article_item_events`, `ArticleItemEventType`, `ArticleItemEventCompaction` if it is replaced,
   and the `ReadArticleItemEvents` permission.

## Open checks

- Decide the write endpoint name.
- Decide whether the compaction record stays per article (the horizon) or moves.
